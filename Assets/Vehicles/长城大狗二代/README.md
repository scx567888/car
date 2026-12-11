# 长城大狗二代

展厅车型：哈弗二代大狗 PHEV
原展厅：https://havalvr.gwm.com.cn/hdog/index.html
网页存档：https://web.archive.org/web/20231207211555/https://havalvr.gwm.com.cn/hdog/index.html
模型存档：https://web.archive.org/web/20240312015128id_/https://havalvr.gwm.com.cn/hdog/20230922/dygl/hdog/model/models/H-dog-.dyb
材质配置存档：https://web.archive.org/web/20240312015128id_/https://havalvr.gwm.com.cn/hdog/20230922/dygl/hdog/model/dygl.cfg

外观验证车。资产配置参照 2023 款 DHT-PHEV 105 km 潮电版 Plus 的参数底稿，展厅模型的具体销售配置待核实。

- 整车入口为 USD/Vehicle.usda，描述文件为 Vehicle.json，Unity 预览预制体为 Unity/Vehicle.prefab。
- Raw/长城大狗二代.zip 保留原始下载包。原展厅可用的六张贴图已迁入 USD，原档缺少的轮胎和灯壳贴图继续使用基础材质。
- 整车保留 129 个网格、223,955 个三角面。四门、轮组和制动按 1.0 规范分层。后制动盘和卡钳成组校正，原后盘圆心分别偏离轮轴约 77 毫米，保留原安装深度。
- 四门玻璃按可收纳范围设置部分行程。尾门及左右撑杆联动，天窗可单独打开。机盖外皮独立，机舱内部及独立悬挂几何在原模型中未能确认，机盖保持关闭。
- 已绑定车身侧尾灯的示宽、制动、左右转向和尾门顶部高位制动灯。骨形导光区共用红色示宽和琥珀色转向，转向时覆盖同侧示宽。前灯、倒车灯、雾灯及尾门内侧灯具保持静态。[尾灯总成拆解](https://dengdengschool.com/article/dengjuchaijie/2813.html)
- Unity TestScene 验证四角轮组滚转与转向、制动盘滚转、卡钳随转向及跳动、29 个动作的行程与复位、后灯开关及叠加效果。驾驶物理和破坏效果待接入。

## 本车对规范的验证结果

- 高位制动灯装在尾门顶部，目录草稿写的是后挡下沿。这两种布置应由实际装配位置决定。
- 同一块导光件可承担两个功能，本车用独立光区和材质遮罩限定亮区，再由描述文件控制亮度和优先级。尾门内外灯之间的接缝属于真实装配边界，内外两侧的功能还需分别核实。
- 动作目标的文档示例使用以 /Vehicle 开头的路径，Unity USD 导入器读取相对于 /Vehicle 的路径。本车的两段轨迹按导入器可读的格式保存。
