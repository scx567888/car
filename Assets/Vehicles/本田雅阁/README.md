# 本田雅阁

## 车型与来源

本车基于新加坡本田 2019 年第十代雅阁官方展厅模型，采用 Lunar Silver Metallic 银色车身。原始展厅模型为右舵。项目中的左舵座舱是由原网格改制的外观版本，具体量产销售配置尚未核定。 [新加坡本田展厅入口存档](https://web.archive.org/web/20191119174653/https://www.honda.com.sg/new-cars/sedan/accord/caritem/carmodelitem/10.html) · [原始 3D 展厅](https://honda.3dconfiguration.com/)

- [USD/Vehicle.usda](USD/Vehicle.usda) 是整车入口，[Vehicle.json](Vehicle.json) 记录部件路径、关节参数及来源。
- [Unity/Vehicle.prefab](Unity/Vehicle.prefab) 是 TestScene 使用的外观预制体，[Unity/VehicleDefinition.asset](Unity/VehicleDefinition.asset) 记录车辆显示名称和预制体引用。
- [Raw/本田雅阁.zip](Raw/本田雅阁.zip) 保留原始右舵模型、场景和材质配置及模型所用贴图。精简后约 35.9 MB，用于复原模型资产。

## 左舵座舱

- 方向盘、仪表和踏板整体移到左侧。制动踏板在油门左侧，车窗和后视镜总控位于左前门。
- 灯光和转向拨杆位于方向盘左侧，雨刷拨杆位于右侧。右侧拨杆的杆体曾被换侧时的范围判定漏掉，现已按原始网格部件与拨环、标识对齐。 [本田方向盘控制图解](https://owners.honda.com/utility/download?path=%2Fstatic%2Fpdfs%2F2019%2FAccord+Sedan%2F2019_Accord_4D_Steering_Wheel_Controls.pdf)
- 中央扶手台按左舵电子换挡车型布置，换挡和驻车控制位于左侧，双杯架位于右侧。启动键在方向盘右侧靠中控处，原孔位已补面。 [本田扶手台实车照片](https://hondanews.com/en-US/releases/release-3cd1219f648f4be3976b48b610418f00/photos/98) · [本田仪表台图解](https://owners.honda.com/utility/download?path=%2Fstatic%2Fpdfs%2F2018%2FAccord+Sedan%2F2018_ACCORD_4D_Dashboard_Details.pdf)

## Unity 验证

在 TestScene 中检查了左舵座舱和两侧拨杆的渲染，并验证四门独立开合与复位，以及车轮滚转时制动盘随转、卡钳保持固定。当前资产为外观预览版，灯具和座舱控件为静态外观。
