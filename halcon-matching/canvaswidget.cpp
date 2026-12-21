#include "pch.h"
#include "canvaswidget.h"

// 构造画布控件。
CanvasWidget::CanvasWidget(QWidget* parent)
    : QWidget(parent)
    , backgroundColor_(QColor(17, 24, 39))
    , scale_(1.0)
    , dragging_(false)
    , roiMode_(false)
    , roiDragging_(false)
{
    setObjectName("canvas");
    setMinimumSize(200, 200);
    setMouseTracking(true);
    setFocusPolicy(Qt::StrongFocus);
    // 自行绘制整个背景，减少每帧的无效重绘
    setAttribute(Qt::WA_OpaquePaintEvent, true);
    setAttribute(Qt::WA_NoSystemBackground, true);
}

// 设置图像并复位视图。
void CanvasWidget::setImage(const QImage& image)
{
    image_ = image;
    pixmap_ = QPixmap::fromImage(image_);
    resetView();
    update();
}

// 清除图像。
void CanvasWidget::clearImage()
{
    image_ = QImage();
    pixmap_ = QPixmap();
    update();
}

// 自适应缩放并居中。
void CanvasWidget::resetView()
{
    if (image_.isNull())
    {
        scale_ = 1.0;
        offset_ = QPointF(0, 0);
        return;
    }

    const double sx = static_cast<double>(width()) / image_.width();
    const double sy = static_cast<double>(height()) / image_.height();
    scale_ = qBound(0.01, qMin(sx, sy) * 0.98, 100.0);
    offset_ = QPointF(
        (width() - image_.width() * scale_) / 2.0,
        (height() - image_.height() * scale_) / 2.0);
}

// 绘制图像。
void CanvasWidget::paintEvent(QPaintEvent*)
{
    QPainter painter(this);
    painter.fillRect(rect(), backgroundColor_);
    const bool lightBackground = backgroundColor_.lightness() > 128;

    if (image_.isNull())
    {
        painter.setPen(lightBackground ? QColor(120, 120, 120) : QColor(255, 255, 255));
        painter.drawText(rect(), Qt::AlignCenter, "图像预览区");
        return;
    }

    // 缩小时平滑、放大时用最近邻（更快，也更能看清像素）
    painter.setRenderHint(QPainter::SmoothPixmapTransform, scale_ < 1.0);
    if (!pixmap_.isNull())
    {
        painter.drawPixmap(QRectF(offset_, QSizeF(pixmap_.width() * scale_, pixmap_.height() * scale_)), pixmap_, QRectF(pixmap_.rect()));
    }

    if (roiMode_ && !roi_.isEmpty())
    {
        // ROI 保存在图像坐标，绘制时换算到控件坐标
        const QRectF roiWidget(offset_ + roi_.topLeft() * scale_, roi_.size() * scale_);
        QPen pen(QColor(34, 211, 238), 2.0);
        pen.setStyle(Qt::DashLine);
        painter.setPen(pen);
        painter.setBrush(Qt::NoBrush);
        painter.drawRect(roiWidget);
    }

    // 放大到一定程度后显示像素网格和像素值
    if (scale_ >= 6.0)
    {
        const QRectF imageRect(offset_, QSizeF(image_.width() * scale_, image_.height() * scale_));
        const QRectF visible = imageRect.intersected(QRectF(rect()));
        if (!visible.isEmpty())
        {
            const int firstCol = qBound(0, qFloor((visible.left() - offset_.x()) / scale_), image_.width() - 1);
            const int lastCol = qBound(0, qCeil((visible.right() - offset_.x()) / scale_), image_.width() - 1);
            const int firstRow = qBound(0, qFloor((visible.top() - offset_.y()) / scale_), image_.height() - 1);
            const int lastRow = qBound(0, qCeil((visible.bottom() - offset_.y()) / scale_), image_.height() - 1);

            // 网格线
            QPen gridPen(QColor(255, 255, 255, 45));
            gridPen.setWidthF(1.0);
            painter.setPen(gridPen);
            for (int col = firstCol; col <= lastCol + 1; ++col)
            {
                const double x = offset_.x() + col * scale_;
                painter.drawLine(QPointF(x, visible.top()), QPointF(x, visible.bottom()));
            }
            for (int row = firstRow; row <= lastRow + 1; ++row)
            {
                const double y = offset_.y() + row * scale_;
                painter.drawLine(QPointF(visible.left(), y), QPointF(visible.right(), y));
            }

            // 每格的像素值（格子够大时才显示，避免拥挤）
            if (scale_ >= 14.0)
            {
                QFont valueFont = font();
                valueFont.setPixelSize(qBound(7, static_cast<int>(scale_ * 0.35), 14));
                painter.setFont(valueFont);
                for (int row = firstRow; row <= lastRow; ++row)
                {
                    for (int col = firstCol; col <= lastCol; ++col)
                    {
                        const QRectF cell(offset_.x() + col * scale_, offset_.y() + row * scale_, scale_, scale_);
                        const int gray = qGray(image_.pixel(col, row));
                        painter.setPen(gray > 128 ? QColor(20, 20, 20) : QColor(225, 225, 225));
                        painter.drawText(cell, Qt::AlignCenter, QString::number(gray));
                    }
                }
            }
        }
    }
}

// 开启/关闭 ROI 框选模式。
void CanvasWidget::setRoiMode(bool enabled)
{
    roiMode_ = enabled;
    setCursor(enabled ? Qt::CrossCursor : Qt::ArrowCursor);
}

// 设置 ROI。
void CanvasWidget::setRoi(const QRectF& roi)
{
    roi_ = roi;
    update();
}

// 设置画布背景色。
void CanvasWidget::setBackgroundColor(const QColor& color)
{
    backgroundColor_ = color;
    update();
}

// 滚轮以光标为中心缩放。
void CanvasWidget::wheelEvent(QWheelEvent* event)
{
    if (image_.isNull())
    {
        QWidget::wheelEvent(event);
        return;
    }

    const double steps = event->angleDelta().y() / 120.0;
    const double newScale = qBound(0.02, scale_ * qPow(1.25, steps), 100.0);
    const QPointF cursor = event->position();
    const QPointF imagePos = (cursor - offset_) / scale_;
    scale_ = newScale;
    offset_ = cursor - imagePos * scale_;
    update();
    event->accept();
}

// 按下左键开始拖动。
void CanvasWidget::mousePressEvent(QMouseEvent* event)
{
    if (roiMode_ && event->button() == Qt::LeftButton && !image_.isNull())
    {
        roiDragging_ = true;
        roiStart_ = widgetToImage(event->pos());
        roi_ = QRectF(roiStart_, roiStart_);
        update();
        return;
    }
    if (event->button() == Qt::LeftButton && !image_.isNull())
    {
        dragging_ = true;
        lastMouse_ = event->pos();
        setCursor(Qt::ClosedHandCursor);
    }
    QWidget::mousePressEvent(event);
}

// 拖动平移，或上报像素信息。
void CanvasWidget::mouseMoveEvent(QMouseEvent* event)
{
    if (roiDragging_)
    {
        const QPointF current = widgetToImage(event->pos());
        roi_ = QRectF(roiStart_, current).normalized();
        update();
        return;
    }
    if (dragging_)
    {
        const QPoint delta = event->pos() - lastMouse_;
        lastMouse_ = event->pos();
        offset_ += delta;
        update();
    }
    else
    {
        const QPointF imagePos = widgetToImage(event->pos());
        const int col = qFloor(imagePos.x());
        const int row = qFloor(imagePos.y());
        if (!image_.isNull() && col >= 0 && row >= 0 && col < image_.width() && row < image_.height())
        {
            emit pixelInfoChanged(row, col, qGray(image_.pixel(col, row)), true);
        }
        else
        {
            emit pixelInfoChanged(0, 0, 0, false);
        }
    }
    QWidget::mouseMoveEvent(event);
}

// 松开左键结束拖动。
void CanvasWidget::mouseReleaseEvent(QMouseEvent* event)
{
    if (roiDragging_ && event->button() == Qt::LeftButton)
    {
        roiDragging_ = false;
        if (roi_.width() >= 2 && roi_.height() >= 2)
        {
            emit roiSelected(roi_);
        }
        return;
    }
    if (event->button() == Qt::LeftButton)
    {
        dragging_ = false;
        unsetCursor();
    }
    QWidget::mouseReleaseEvent(event);
}

// 双击复位视图。
void CanvasWidget::mouseDoubleClickEvent(QMouseEvent* event)
{
    if (event->button() == Qt::LeftButton && !image_.isNull())
    {
        resetView();
        update();
    }
    QWidget::mouseDoubleClickEvent(event);
}

// 控件坐标转图像坐标。
QPointF CanvasWidget::widgetToImage(const QPointF& point) const
{
    if (scale_ <= 0)
    {
        return QPointF();
    }
    return (point - offset_) / scale_;
}
