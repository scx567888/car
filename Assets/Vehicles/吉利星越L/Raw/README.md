# 吉利星越L原始资料

来源为[吉利全球 3D 展厅](https://global.geely.com/digital/3d/en/p155)，海外 **Monjaro EM-i（P155，插混）**。从[场景 JSON](https://global.geely.com/digital/3d/2149545.json)定位 P155，按包内 `P155_SourceManifest.json` 下载车身、轮端、字标、开合动画和贴图。

其中 27 张贴图采用官网的 Basis 格式。配置中的 `P155_CarPaint_Yin` 对应材质 `XX-P155_CarPaint_Yin`。

场景使用的蓝色车漆 `P155_CarPaint_Lan` 引用 `HDR01` 环境反射图和 `P155_AO.basis`。AO 贴图读红通道，用第二套 UV，强度为 0.7。

原配置的车漆金属度为 1、光泽度为 55。Blender 渲染预览可用包内 `HDR01.png` 图集顶部的环境图，避免用强面积灯替代展厅反射。车漆预览粗糙度可设为 0.43 以减弱反差。检查车身形状时可切到实体模式，选用工作室灯光并关闭腔体效果。

[下载留档](吉利星越L.zip)
