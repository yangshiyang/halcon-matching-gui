#include "pch.h"
#include "halconmatching.h"
#include <QtWidgets/QApplication>

int main(int argc, char* argv[])
{
    QApplication app(argc, argv);
    halconmatching window;
    window.show();
    return app.exec();
}
