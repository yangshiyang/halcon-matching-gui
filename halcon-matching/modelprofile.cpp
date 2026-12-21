#include "pch.h"
#include "modelprofile.h"

// 返回 5 个内置型号配置。
const QVector<ModelProfile>& modelProfiles()
{
    static const QVector<ModelProfile> profiles = {
        buildModel1Lanmo(),
        buildModel2FrontCu(),
        buildModel3FrontAl(),
        buildModel4BackAl(),
        buildModel5BackCu(),
    };
    return profiles;
}
