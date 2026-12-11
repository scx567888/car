# 吉利星越L原始资料

来源为[吉利全球 3D 展厅](https://global.geely.com/digital/3d/en/p155)，海外 **Monjaro EM-i（P155，插混）**。从[场景 JSON](https://global.geely.com/digital/3d/2149545.json)定位 P155，按包内 `P155_SourceManifest.json` 下载车身、轮端、字标、开合动画和贴图。

其中 27 张贴图采用官网的 Basis 格式。配置中的 `P155_CarPaint_Yin` 对应材质 `XX-P155_CarPaint_Yin`。

场景使用的蓝色车漆 `P155_CarPaint_Lan` 引用 `HDR01` 环境反射图和 `P155_AO.basis`。AO 贴图读红通道，用第二套 UV，强度为 0.7。

原配置的车漆金属度为 1、光泽度为 55。Blender 渲染预览可用包内 `HDR01.png` 图集顶部的环境图，避免用强面积灯替代展厅反射。车漆预览粗糙度可设为 0.43 以减弱反差。检查车身形状时可切到实体模式，选用工作室灯光并关闭腔体效果。

前后门外板使用 `P155_0605.glb` 的原始三角面和法线。门缝旁的局部折线在无贴图材质下仍可见，重新计算平滑法线也会保留其中几处。车身 GLB 还含当前装配未选用的轮圈、轮胎、卡钳和尾标。按对应展厅配置装配所选组合，备用网格可在 Blender 中单独隐藏保留。

车身采用主 GLB 的闭合姿态。重建本包的展示组合时，显示 `P155_wheel_Dibiao.glb` 轮组和 `P155_R_logo.glb` 尾标，保留主 GLB 中对应的备用组合，避免同位置重叠。Basis 贴图先用 `basisu -unpack -file <文件.basis> -no_ktx` 解码为 PNG，优先取 RGBA32 输出并保留所需通道。法线、AO 和遮罩在 Blender 中按 Non-Color 载入。

[下载留档](吉利星越L.zip)
