#pragma once

#include <QtWidgets>

// 图像显示画布：支持滚轮缩放、左键拖动、双击复位与像素信息。
class CanvasWidget : public QWidget
{
    Q_OBJECT

public:
    explicit CanvasWidget(QWidget* parent = nullptr);

    // 设置要显示的图像并复位视图。
    void setImage(const QImage& image);
    // 清除当前图像。
    void clearImage();
    // 当前图像。
    QImage image() const { return image_; }
    // 开启/关闭 ROI 框选模式。
    void setRoiMode(bool enabled);
    // 当前 ROI（图像坐标）。
    QRectF roi() const { return roi_; }
    // 设置 ROI。
    void setRoi(const QRectF& roi);
    // 设置画布背景色（跟随主题）。
    void setBackgroundColor(const QColor& color);

signals:
    // 鼠标位置对应的像素信息（valid 表示在图像范围内）。
    void pixelInfoChanged(int row, int col, int gray, bool valid);
    // 完成框选（图像坐标）。
    void roiSelected(const QRectF& roi);

protected:
    void paintEvent(QPaintEvent* event) override;
    void wheelEvent(QWheelEvent* event) override;
    void mousePressEvent(QMouseEvent* event) override;
    void mouseMoveEvent(QMouseEvent* event) override;
    void mouseReleaseEvent(QMouseEvent* event) override;
    void mouseDoubleClickEvent(QMouseEvent* event) override;

private:
    // 把控件坐标转换为图像坐标。
    QPointF widgetToImage(const QPointF& point) const;
    // 按窗口大小自适应并居中。
    void resetView();

    QImage image_;
    QPixmap pixmap_;
    QColor backgroundColor_;
    double scale_;
    QPointF offset_;
    bool dragging_;
    QPoint lastMouse_;
    bool roiMode_;
    bool roiDragging_;
    QPointF roiStart_;
    QRectF roi_;
};
