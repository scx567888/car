# 汽车 USD 目录规范

本文规定一辆车的 `usd/` 文件夹结构和资产命名。范围包括整车入口、零件与总成、材质、贴图、独立动画及未装配网格。

同一零件或用途跨车型沿用同一名称。按实际装配和配置选用清单中的条目，例如车漆颜色、充电附件和左右灯具位置。

## 1. 文件夹结构

```text
usd/
  Vehicle.usda
  Parts/
  Materials/
  Textures/
  Animations/
  Unused/
```

| 路径 | 放什么 |
| --- | --- |
| `Vehicle.usda` | 整车入口。引入车辆装配和各段具名动作。 |
| `Parts/` | 平铺零件、总成和共用网格。专用几何、材质绑定和随同编辑的小部件由零件文件保存。 |
| `Materials/` | 平铺材质。一份 USDA 对应一种配方，可被多个零件引用。 |
| `Textures/` | 平铺图片。由材质使用相对路径引用。 |
| `Animations/` | 一段具名动作一份 USDA。一个动作可以记录多个部件的轨迹。 |
| `Unused/` | 当前整车装配未引用、仍需留存的来源网格。 |

文件目录保持平铺，机械层级由装配树表达。例如 `Parts/Door_FL_Glass.usda` 组装在 `/Vehicle/Bodywork/Door_FL/Door_FL_Glass` 上。玻璃随车门转动，也能相对车门升降。独立动作统一由 `Vehicle.usda` 引入组合后的 `/Vehicle/Animations`。

## 2. 命名规律

- **位置按驾驶员面向车头定义。** 左前 `FL`、右前 `FR`、左后 `RL`、右后 `RR`。左右侧用 `L`、`R`，前后轴用 `F`、`R`。座位例为 `R1L` 第一排左座和 `R2` 第二排。
- **零件使用用途名和位置码。** 总成用 `Door_FL`，其子件用 `Door_FL_Glass`、`Door_FL_InnerHandle`。用 PascalCase 写用途词，用下划线隔开位置、附属件或变体。零件文件和其根 prim 同名。只承载本体几何的子节点可以留在该零件内，命名为 `Mesh`。
- **共用网格用可辨认的作用域。** `FrontDoorGlass_SharedMesh` 表示两扇前门玻璃共用的形状。两个零件各自保存安装变换和材质绑定。用途及位置均无法进一步区分的同类实例，使用稳定序号。
- **材质按用途和配方命名。** 例如 `BodyPaint_Green.usda`、`LampLens_Clear.usda`。贴图按用途和通道命名，例如 `BodyPaint_Occlusion.png`。通道统一使用 `BaseColor`、`Normal`、`Occlusion`、`Roughness`、`Metallic`、`Emissive`、`Opacity`。同一图片供多个输入使用时，写出实际通道。扩展名与图片编码一致。
- **动作按部件和方向命名。** `HoodOpen`、`HoodClose`、`Glass_FLLower` 各代表一段动作。每条轨迹记录目标部件、变换属性及关键帧。
- **来源标签保留在 USD 元数据里。** 文件名直接使用零件或资源用途。历史面组确实只能按来源区分时，清单注明所属部件或已知用途，如 `BodyShell_Detail_DI`。

## 3. 路径与用途逐项清单

下面列出 1 个整车入口、184 个零件文件、63 个材质、15 张贴图、10 段动作和 8 份未装配网格。正文中的文件路径均相对于 `usd/`，例如 `Parts/Door_FL.usda`。以 `/Vehicle` 开头的路径表示 USD 场景节点。

### 整车入口

| 路径 | 对应内容 |
| --- | --- |
| `Vehicle.usda` | 整车打开入口。以 `/Vehicle` 为默认根，组装车身、轮组、制动组，并在 `/Vehicle/Animations` 下引入各个动作。 |

### 车身、前盖和尾门

| 路径 | 对应内容 |
| --- | --- |
| `Parts/BodyShell.usda` | 固定车身总成。装配前挡、固定灯具、雨刮、充电口和外覆盖件。 |
| `Parts/BodyShell_ExteriorDetail.usda` | 固定车身外饰的源组合网格，保留饰条、灯具周边及其他外观面组。 |
| `Parts/BodyShell_PaintSurfaces.usda` | 固定车身的外部漆面网格。门和前后盖各有自己的漆面网格。 |
| `Parts/Roof.usda` | 固定车顶的外部覆盖面。 |
| `Parts/FrontPlate.usda` | 车头牌照板及其显示表面。 |
| `Parts/RearPlate.usda` | 安装在固定车身上的后牌照板及其显示表面。 |
| `Parts/Hood.usda` | 前盖总成及其开合枢轴，装配前盖外皮和锁扣。 |
| `Parts/Hood_Skin.usda` | 前盖漆面板，随前盖总成翻转。 |
| `Parts/HoodLatch.usda` | 安装在前盖总成中的锁扣几何。 |
| `Parts/HoodStrut_L.usda` | 左前盖撑杆实例，使用共用撑杆网格。 |
| `Parts/HoodStrut_R.usda` | 右前盖撑杆实例，使用共用撑杆网格。 |
| `Parts/HoodStrut_SharedMesh.usda` | 左右前盖撑杆共用的几何。各自的变换由左右零件文件保存。 |
| `Parts/Hatch.usda` | 尾门总成及其开合枢轴，装配尾门外皮、内饰、后挡、尾门侧灯和高位制动灯。 |
| `Parts/Hatch_Skin.usda` | 尾门外部漆面板，随尾门开启。 |
| `Parts/Hatch_InnerTrim.usda` | 尾门朝行李厢一侧的内饰和细节组合网格。 |
| `Parts/HatchStrut_L_01.usda` | 左侧尾门撑杆的第一个源安装实例，保留独立变换和动画目标。 |
| `Parts/HatchStrut_L_02.usda` | 左侧尾门撑杆的第二个源安装实例，与 01 共用几何。 |
| `Parts/HatchStrut_L_SharedMesh.usda` | 左侧两个尾门撑杆实例共用的几何。 |
| `Parts/HatchStrut_R_01.usda` | 右侧尾门撑杆的第一个源安装实例，保留独立变换和动画目标。 |
| `Parts/HatchStrut_R_02.usda` | 右侧尾门撑杆的第二个源安装实例，与 01 共用几何。 |
| `Parts/HatchStrut_R_SharedMesh.usda` | 右侧两个尾门撑杆实例共用的几何。 |
| `Parts/Glass_Windshield.usda` | 固定在车身上的前挡风玻璃。 |
| `Parts/Glass_Rear.usda` | 安装在尾门上的后挡风玻璃，随尾门整体运动。 |
| `Parts/Underbody.usda` | 车底装配入口，包含悬架展示、前部支架和前盖撑杆节点。 |
| `Parts/FrontSupportBracket.usda` | 前部支架的源网格，安装在车身下部结构，前盖动画包含它的轨迹。 |
| `Parts/SuspensionDisplay.usda` | 源模型的悬架展示网格，保留源外观和安装姿态。 |

### 四门和外后视镜

| 路径 | 对应内容 |
| --- | --- |
| `Parts/Door_FL.usda` | 左前门总成。保存开门枢轴，装配门皮、内板、玻璃与把手，并承载同侧外后视镜。 |
| `Parts/Door_FL_Skin.usda` | 左前门外侧漆面板，包含外把手安装开口和边缘。 |
| `Parts/Door_FL_InnerBody.usda` | 左前门内侧板和饰件的组合网格，随门开合。 |
| `Parts/Door_FL_Glass.usda` | 左前门升降玻璃。保留该窗自己的局部节点，引用前门玻璃共用网格。 |
| `Parts/Door_FL_InnerHandle.usda` | 左前门乘员舱侧内拉手，带自己的活动轴和几何。 |
| `Parts/Door_FL_OuterHandleAssembly.usda` | 左前门可整套拆装的外把手，包含固定指槽、活动盖板和连接件。 |
| `Parts/Door_FR.usda` | 右前门总成。保存开门枢轴，装配门皮、内板、玻璃与把手，并承载同侧外后视镜。 |
| `Parts/Door_FR_Skin.usda` | 右前门外侧漆面板，包含外把手安装开口和边缘。 |
| `Parts/Door_FR_InnerBody.usda` | 右前门内侧板和饰件的组合网格，随门开合。 |
| `Parts/Door_FR_Glass.usda` | 右前门升降玻璃。保留该窗自己的局部节点，引用前门玻璃共用网格。 |
| `Parts/Door_FR_InnerHandle.usda` | 右前门乘员舱侧内拉手，带自己的活动轴和几何。 |
| `Parts/Door_FR_OuterHandleAssembly.usda` | 右前门可整套拆装的外把手，包含固定指槽、活动盖板和连接件。 |
| `Parts/Door_RL.usda` | 左后门总成。保存开门枢轴，装配门皮、内板、玻璃与把手。 |
| `Parts/Door_RL_Skin.usda` | 左后门外侧漆面板，包含外把手安装开口和边缘。 |
| `Parts/Door_RL_InnerBody.usda` | 左后门内侧板和饰件的组合网格，随门开合。 |
| `Parts/Door_RL_Glass.usda` | 左后门升降玻璃。保留该窗自己的局部节点，引用后门玻璃共用网格。 |
| `Parts/Door_RL_InnerHandle.usda` | 左后门乘员舱侧内拉手，带自己的活动轴和几何。 |
| `Parts/Door_RL_OuterHandleAssembly.usda` | 左后门可整套拆装的外把手，包含固定指槽、活动盖板和连接件。 |
| `Parts/Door_RR.usda` | 右后门总成。保存开门枢轴，装配门皮、内板、玻璃与把手。 |
| `Parts/Door_RR_Skin.usda` | 右后门外侧漆面板，包含外把手安装开口和边缘。 |
| `Parts/Door_RR_InnerBody.usda` | 右后门内侧板和饰件的组合网格，随门开合。 |
| `Parts/Door_RR_Glass.usda` | 右后门升降玻璃。保留该窗自己的局部节点，引用后门玻璃共用网格。 |
| `Parts/Door_RR_InnerHandle.usda` | 右后门乘员舱侧内拉手，带自己的活动轴和几何。 |
| `Parts/Door_RR_OuterHandleAssembly.usda` | 右后门可整套拆装的外把手，包含固定指槽、活动盖板和连接件。 |
| `Parts/FrontDoorGlass_SharedMesh.usda` | 左右前门共用的玻璃形状。安装、升降各由所属前门文件保存。 |
| `Parts/RearDoorGlass_SharedMesh.usda` | 左右后门共用的玻璃形状。安装、升降各由所属后门文件保存。 |
| `Parts/Mirror_L.usda` | 安装在左前门上的左外后视镜总成。 |
| `Parts/Mirror_R.usda` | 安装在右前门上的右外后视镜总成。 |
| `Parts/MirrorHead_L.usda` | 可折叠的左外后视镜镜头，包含本体、镜片及侧转向灯装配。 |
| `Parts/MirrorHead_R.usda` | 可折叠的右外后视镜镜头，包含本体、镜片及侧转向灯装配。 |
| `Parts/MirrorGlass_L.usda` | 左外后视镜可单独调角的镜片。 |
| `Parts/MirrorGlass_R.usda` | 右外后视镜可单独调角的镜片。 |

### 充电口和前雨刮

| 路径 | 对应内容 |
| --- | --- |
| `Parts/ChargePort.usda` | 固定在左后车身的充电口总成，组合槽体、插座与固定铰链件。 |
| `Parts/ChargePort_GBACDCInlets.usda` | 国标交流与直流充电插座几何，包含接口与可见触点面组。 |
| `Parts/ChargePort_HingeWell.usda` | 给活动铰链留出空间的固定侧凹部。 |
| `Parts/ChargePort_Tray.usda` | 固定充电槽的成型托盘和入口边界。 |
| `Parts/ChargePort_WarningAndTethers.usda` | 槽内警示标记及系绳连接位置的网格。 |
| `Parts/ChargePortDoor.usda` | 左后充电口盖总成，保存枢轴并承载随盖运动的零件。 |
| `Parts/ChargePortDoor_Liner.usda` | 充电口盖朝槽体一侧的内衬面板。 |
| `Parts/ChargePortDoor_ReleaseAndLabel.usda` | 充电口盖内侧释放件和标识的组合网格。 |
| `Parts/ChargePortHingeArm.usda` | 随充电盖运动的弯曲铰链臂。 |
| `Parts/ChargePortHingeBracket.usda` | 装在固定槽体侧的铰链支架。 |
| `Parts/ChargePortHingePin.usda` | 充电口固定侧铰链销。 |
| `Parts/ChargePortLidMount.usda` | 铰链臂在活动盖板侧的安装座。 |
| `Parts/Cowl_WiperMount.usda` | 前挡下缘前围盖板上的雨刮安装区域。 |
| `Parts/FrontWiper_L.usda` | 左前雨刮总成，装配主轴、刮臂与刮片。 |
| `Parts/FrontWiper_R.usda` | 右前雨刮总成，装配主轴、刮臂与刮片。 |
| `Parts/FrontWiper_L_Spindle.usda` | 左前雨刮主轴的可见几何。 |
| `Parts/FrontWiper_R_Spindle.usda` | 右前雨刮主轴的可见几何。 |
| `Parts/FrontWiperArm_L.usda` | 左前雨刮刮臂，带动左刮片扫过前挡。 |
| `Parts/FrontWiperArm_R.usda` | 右前雨刮刮臂，带动右刮片扫过前挡。 |
| `Parts/FrontWiperBlade_L.usda` | 左前雨刮刮片，挂在左刮臂下并随前挡曲面微调。 |
| `Parts/FrontWiperBlade_R.usda` | 右前雨刮刮片，挂在右刮臂下并随前挡曲面微调。 |

### 灯具

| 路径 | 对应内容 |
| --- | --- |
| `Parts/HeadLamp_L.usda` | 左前大灯总成，装配灯壳、透镜、主发光面及相关子件。 |
| `Parts/HeadLamp_L_Housing.usda` | 左前大灯的灯壳和内部结构面。 |
| `Parts/HeadLamp_L_Lens.usda` | 左前大灯的透明外罩。 |
| `Parts/HeadLamp_L_Emitter.usda` | 左前大灯主发光面。近光与远光共用光学面时，两个功能可引用同一几何。 |
| `Parts/FrontDayLamp_L.usda` | 左侧前日行灯总成，位于同侧前灯内。 |
| `Parts/FrontDayLamp_L_Emitter.usda` | 左侧前日行灯独立发光面。 |
| `Parts/FrontTurnLamp_L.usda` | 左侧前转向灯总成，位于同侧前灯内。 |
| `Parts/FrontTurnLamp_L_Emitter.usda` | 左侧前转向灯独立发光面。 |
| `Parts/SideTurnLamp_L.usda` | 左外后视镜上的侧转向灯总成，随镜头运动。 |
| `Parts/SideTurnLamp_L_Emitter.usda` | 左外后视镜上的侧转向发光面。 |
| `Parts/TailInner_L.usda` | 左侧尾门内尾灯总成，装在尾门上并随尾门开合。 |
| `Parts/TailInner_L_Housing.usda` | 左侧尾门内尾灯的灯壳和内部结构。 |
| `Parts/TailInner_L_Lens.usda` | 左侧尾门内尾灯的透镜或透明外罩。 |
| `Parts/TailInner_L_Emitter.usda` | 左侧尾门内尾灯的常规发光面，单独驱动的专用光区各有文件。 |
| `Parts/TailOuter_L.usda` | 左侧外尾灯总成，装在固定车身上。 |
| `Parts/TailOuter_L_Housing.usda` | 左侧外尾灯的灯壳和内部结构。 |
| `Parts/TailOuter_L_Lens.usda` | 左侧外尾灯的透镜或透明外罩。 |
| `Parts/TailOuter_L_Emitter.usda` | 左侧外尾灯的常规发光面，转向光区单独保存。 |
| `Parts/RearTurnEmitter_L.usda` | 左侧外尾灯上的独立后转向光区，随固定车身。 |
| `Parts/HeadLamp_R.usda` | 右前大灯总成，装配灯壳、透镜、主发光面及相关子件。 |
| `Parts/HeadLamp_R_Housing.usda` | 右前大灯的灯壳和内部结构面。 |
| `Parts/HeadLamp_R_Lens.usda` | 右前大灯的透明外罩。 |
| `Parts/HeadLamp_R_Emitter.usda` | 右前大灯主发光面。近光与远光共用光学面时，两个功能可引用同一几何。 |
| `Parts/FrontDayLamp_R.usda` | 右侧前日行灯总成，位于同侧前灯内。 |
| `Parts/FrontDayLamp_R_Emitter.usda` | 右侧前日行灯独立发光面。 |
| `Parts/FrontTurnLamp_R.usda` | 右侧前转向灯总成，位于同侧前灯内。 |
| `Parts/FrontTurnLamp_R_Emitter.usda` | 右侧前转向灯独立发光面。 |
| `Parts/SideTurnLamp_R.usda` | 右外后视镜上的侧转向灯总成，随镜头运动。 |
| `Parts/SideTurnLamp_R_Emitter.usda` | 右外后视镜上的侧转向发光面。 |
| `Parts/TailInner_R.usda` | 右侧尾门内尾灯总成，装在尾门上并随尾门开合。 |
| `Parts/TailInner_R_Housing.usda` | 右侧尾门内尾灯的灯壳和内部结构。 |
| `Parts/TailInner_R_Lens.usda` | 右侧尾门内尾灯的透镜或透明外罩。 |
| `Parts/TailInner_R_Emitter.usda` | 右侧尾门内尾灯的常规发光面，单独驱动的专用光区各有文件。 |
| `Parts/TailOuter_R.usda` | 右侧外尾灯总成，装在固定车身上。 |
| `Parts/TailOuter_R_Housing.usda` | 右侧外尾灯的灯壳和内部结构。 |
| `Parts/TailOuter_R_Lens.usda` | 右侧外尾灯的透镜或透明外罩。 |
| `Parts/TailOuter_R_Emitter.usda` | 右侧外尾灯的常规发光面，转向光区单独保存。 |
| `Parts/RearTurnEmitter_R.usda` | 右侧外尾灯上的独立后转向光区，随固定车身。 |
| `Parts/HighStopLamp.usda` | 高位制动灯总成，位于后挡下沿并随尾门运动。 |
| `Parts/HighStopLamp_Emitter.usda` | 高位制动灯独立的红色发光面。 |
| `Parts/RearFogEmitter_R.usda` | 右后雾灯的独立发光面，挂在实际安装的灯具下。 |
| `Parts/ReverseEmitter_L.usda` | 左侧尾门灯中的独立倒车灯光区。 |

### 座舱、座椅和顶衬

| 路径 | 对应内容 |
| --- | --- |
| `Parts/Interior.usda` | 座舱总装入口，组合仪表台、中控、顶衬、地毯、座椅和驾驶控制件。 |
| `Parts/Interior_FabricPanel.usda` | 座舱内的织物表面组合网格，保留原始位置和地毯类表面。 |
| `Parts/RearInterior_Trim.usda` | 座舱后部固定内饰的组合网格。 |
| `Parts/Carpet.usda` | 座舱地毯与铺装表面网格。 |
| `Parts/Dashboard.usda` | 仪表台主体，包含显示屏、标记和面板的材质面组。 |
| `Parts/CenterConsole.usda` | 前排之间的中央控制台及该网格的表面细节。 |
| `Parts/InteriorMirror.usda` | 车内后视镜及其可调节镜面。 |
| `Parts/SteeringColumn.usda` | 转向柱区域装配入口，承载方向盘、雨刮拨杆和转向灯拨杆。 |
| `Parts/SteeringWheel.usda` | 可转动的方向盘，包含本体网格和转轴。 |
| `Parts/WiperStalk.usda` | 转向柱上的雨刮控制拨杆。 |
| `Parts/TurnSignalStalk.usda` | 转向柱上的转向信号拨杆。 |
| `Parts/PedalSet.usda` | 驾驶员脚部的踏板组，装配加速踏板和制动踏板。 |
| `Parts/AcceleratorPedal.usda` | 加速踏板和安装枢轴，本体几何保存在 Mesh 子节点。 |
| `Parts/BrakePedal.usda` | 制动踏板和安装枢轴，本体几何保存在 Mesh 子节点。 |
| `Parts/Seat_R1L.usda` | 第一排左座椅总成，装配左前坐垫与独立调节靠背。 |
| `Parts/Seat_R1R.usda` | 第一排右座椅总成，装配右前坐垫与独立调节靠背。 |
| `Parts/SeatCushion_R1L.usda` | 第一排左座椅坐垫和其表面面组。 |
| `Parts/SeatCushion_R1R.usda` | 第一排右座椅坐垫和其表面面组。 |
| `Parts/SeatBack_R1L.usda` | 第一排左座椅靠背，带独立调节枢轴。 |
| `Parts/SeatBack_R1R.usda` | 第一排右座椅靠背，带独立调节枢轴。 |
| `Parts/SeatBench_R2.usda` | 第二排长座椅总成，装配整排坐垫与靠背。 |
| `Parts/BenchCushion_R2.usda` | 第二排连体坐垫，保留源网格上的红色安全带扣面组。 |
| `Parts/BenchBack_R2.usda` | 第二排整排靠背，可作为一个单元放倒。 |
| `Parts/SeatBelt_A.usda` | 源模型安全带 A 组的带体和细节，沿用 A 区分源组。 |
| `Parts/SeatBelt_B.usda` | 源模型安全带 B 组的带体和细节，沿用 B 区分源组。 |
| `Parts/Headliner.usda` | 顶衬和遮阳板安装区的总成，包含顶衬本体网格。 |
| `Parts/SunVisor_L.usda` | 左遮阳板板身，带下翻枢轴和化妆镜盖。 |
| `Parts/SunVisor_R.usda` | 右遮阳板板身，带下翻枢轴和化妆镜盖。 |
| `Parts/SunVisor_L_VanityCover.usda` | 左遮阳板的化妆镜凹位盖板，随左遮阳板翻转。 |
| `Parts/SunVisor_R_VanityCover.usda` | 右遮阳板的化妆镜凹位盖板，随右遮阳板翻转。 |
| `Parts/SunVisorMount_L.usda` | 左遮阳板固定在顶衬侧的支座和安装件。 |
| `Parts/SunVisorMount_R.usda` | 右遮阳板固定在顶衬侧的支座和安装件。 |
| `Parts/SunVisorHingePost_L.usda` | 左遮阳板铰轴处固定在顶衬侧的支柱。 |
| `Parts/SunVisorHingePost_R.usda` | 右遮阳板铰轴处固定在顶衬侧的支柱。 |

### 车轮和制动

| 路径 | 对应内容 |
| --- | --- |
| `Parts/Wheel_FL.usda` | 左前轮滚转总成，组合轮胎和轮圈。 |
| `Parts/Tire_FL.usda` | 左前轮胎及该角安装位置。 |
| `Parts/Rim_FL.usda` | 左前轮圈，随对应车轮滚转。 |
| `Parts/BrakeCarrier_FL.usda` | 左前制动承载总成，装配卡钳和制动盘转子支路。 |
| `Parts/Caliper_FL.usda` | 左前制动卡钳，跟随制动承载件的转向和悬架运动。 |
| `Parts/HubRotor_FL.usda` | 左前制动盘滚转节点，位于制动承载组内，与车轮轴心对齐。 |
| `Parts/BrakeDisc_FL.usda` | 左前制动盘网格，跟随同角转子滚转。 |
| `Parts/Wheel_FR.usda` | 右前轮滚转总成，组合轮胎和轮圈。 |
| `Parts/Tire_FR.usda` | 右前轮胎及该角安装位置，引用右侧轮胎共用网格。 |
| `Parts/Rim_FR.usda` | 右前轮圈，随对应车轮滚转。 |
| `Parts/BrakeCarrier_FR.usda` | 右前制动承载总成，装配卡钳和制动盘转子支路。 |
| `Parts/Caliper_FR.usda` | 右前制动卡钳，跟随制动承载件的转向和悬架运动。 |
| `Parts/HubRotor_FR.usda` | 右前制动盘滚转节点，位于制动承载组内，与车轮轴心对齐。 |
| `Parts/BrakeDisc_FR.usda` | 右前制动盘网格，跟随同角转子滚转。 |
| `Parts/Wheel_RL.usda` | 左后轮滚转总成，组合轮胎和轮圈。 |
| `Parts/Tire_RL.usda` | 左后轮胎及该角安装位置。 |
| `Parts/Rim_RL.usda` | 左后轮圈，随对应车轮滚转。 |
| `Parts/BrakeCarrier_RL.usda` | 左后制动承载总成，装配卡钳和制动盘转子支路。 |
| `Parts/Caliper_RL.usda` | 左后制动卡钳，跟随制动承载件的转向和悬架运动。 |
| `Parts/HubRotor_RL.usda` | 左后制动盘滚转节点，位于制动承载组内，与车轮轴心对齐。 |
| `Parts/BrakeDisc_RL.usda` | 左后制动盘网格，跟随同角转子滚转。 |
| `Parts/Wheel_RR.usda` | 右后轮滚转总成，组合轮胎和轮圈。 |
| `Parts/Tire_RR.usda` | 右后轮胎及该角安装位置，引用右侧轮胎共用网格。 |
| `Parts/Rim_RR.usda` | 右后轮圈，随对应车轮滚转。 |
| `Parts/BrakeCarrier_RR.usda` | 右后制动承载总成，装配卡钳和制动盘转子支路。 |
| `Parts/Caliper_RR.usda` | 右后制动卡钳，跟随制动承载件的转向和悬架运动。 |
| `Parts/HubRotor_RR.usda` | 右后制动盘滚转节点，位于制动承载组内，与车轮轴心对齐。 |
| `Parts/BrakeDisc_RR.usda` | 右后制动盘网格，跟随同角转子滚转。 |
| `Parts/Tire_R_SharedMesh.usda` | 右前胎和右后胎共用的轮胎网格。各角安装姿态在各自零件中保存。 |

### 材质

| 路径 | 对应内容 |
| --- | --- |
| `Materials/BodyPaint_Green.usda` | 绿色车漆，供固定车身、门皮、尾门及同色外把手等漆面复用，连接车漆遮蔽图。 |
| `Materials/BodyShell_Detail_07.usda` | 固定车身外饰组合网格的深色金属面组，07 是源材质编号。 |
| `Materials/BodyShell_Detail_Black.usda` | 固定车身外饰组合网格中的黑色细节面组。 |
| `Materials/BodyShell_Detail_DI.usda` | 固定车身的灰黑金属细节配方，DI 是保留的源面组标识。 |
| `Materials/BrakeDisc_Metal.usda` | 四角制动盘的金属外观。 |
| `Materials/Carpet.usda` | 地毯及相关织物表面的外观，连接地毯底色贴图。 |
| `Materials/ChargePort_BlackPA.usda` | 充电槽、盖内衬和部分支架用的黑色成型塑料配方。 |
| `Materials/ChargePort_CautionDecal.usda` | 充电槽和盖板上警示贴的材质。 |
| `Materials/ChargePort_CautionPictogram.usda` | 充电警示图形面组的材质。 |
| `Materials/ChargePort_ContactBrass.usda` | 充电插座接触件的黄铜色材质。 |
| `Materials/ChargePort_ContactMetal.usda` | 充电接口其他触点与金属细节使用的配方。 |
| `Materials/ChargePort_HingeDark.usda` | 充电口铰链销及相邻面组的深色五金配方。 |
| `Materials/ChargePort_HousingRim.usda` | 充电槽与插座壳体边缘的材质。 |
| `Materials/ChargePort_RubberGasket.usda` | 充电槽密封胶边的橡胶配方。 |
| `Materials/ChargePort_SocketWell.usda` | 充电插座深腔及凹位的深色材质。 |
| `Materials/Chrome_MatteSilver.usda` | 车身和座舱饰件使用的哑光银色镀铬外观。 |
| `Materials/ControlMarking_White.usda` | 门板、中控和拨杆等处白色字符或控制标记的材质。 |
| `Materials/Dashboard_Marking.usda` | 仪表台透明标记的配方，连接仪表台标记贴图。 |
| `Materials/DashboardScreen_A.usda` | 仪表台屏幕 A，与 B 共用贴图，原件发光倍率约 0.7098。 |
| `Materials/DashboardScreen_B.usda` | 仪表台屏幕 B，与 A 共用贴图，原件发光倍率约 0.7490。 |
| `Materials/Detail_Cyan.usda` | 后门内饰、方向盘及部分灯壳面组共用的青色细节材质。 |
| `Materials/DoorTrim_Black.usda` | 四门内饰板的黑色饰面。 |
| `Materials/DoorTrim_Stitching.usda` | 四门内饰线迹面组的材质。 |
| `Materials/ExteriorBadge.usda` | 车身与尾门组合网格中标志和徽标的表面材质。 |
| `Materials/FrontCompartmentPlastic.usda` | 前围雨刮安装区、前舱及撑杆周边面组使用的塑料配方。 |
| `Materials/FrontDoor_Marking.usda` | 两扇前门内饰的标记配方，连接前门底色和发光共用图。 |
| `Materials/FrontDoorTrim_68.usda` | 两扇前门内侧组合网格中的饰件配方，68 是源材质编号。 |
| `Materials/FrontSeat_TrimRed.usda` | 左右前座椅坐垫红色饰件的材质。 |
| `Materials/Headliner_Fabric.usda` | 顶衬与遮阳板板身使用的织物配方，连接织纹法线图。 |
| `Materials/HeadlinerPlastic_White.usda` | 顶衬附件和遮阳板固定座使用的浅色塑料材质。 |
| `Materials/HighMountStop_EmitterOff.usda` | 高位制动灯发光区域的熄灭态基线材质。 |
| `Materials/HoodStrut_Trim.usda` | 左右前盖撑杆的修饰材质面组。 |
| `Materials/InteriorLeather_Black.usda` | 门饰、仪表台和中控等面组使用的黑色内饰皮革。 |
| `Materials/InteriorPlastic_Black_A.usda` | 门板、顶衬等使用的黑塑料 A。源参数为金属度 0、粗糙度约 0.7751。 |
| `Materials/InteriorPlastic_Black_B.usda` | 门板、仪表台和方向盘等使用的黑塑料 B。源参数为金属度 1、粗糙度约 0.9091。 |
| `Materials/InteriorTrim_GlossBlack.usda` | 门饰、仪表台和中控的高光黑饰面。 |
| `Materials/Lamp_WhiteEmitterOff.usda` | 多个白色发光面熄灭时的基线材质。 |
| `Materials/LampLens_Clear.usda` | 多个前后灯罩共用的透明透镜材质。 |
| `Materials/LicensePlate.usda` | 牌照表面材质，连接牌照图案的底色与发光输入。 |
| `Materials/Metal_BrushedSilver.usda` | 仪表台、门板与卡钳等源面组使用的拉丝银色金属配方。 |
| `Materials/Metal_StainlessSteel.usda` | 轮圈、车身饰件和部分灯壳共用的不锈钢外观。 |
| `Materials/Mirror_Reflective.usda` | 左右外镜和车内后视镜共用的反射镜面材质。 |
| `Materials/MirrorIndicator_Housing.usda` | 外后视镜转向灯灯壳面组的材质。 |
| `Materials/OuterHandle_LinkageAlloy.usda` | 四门外把手可动连接件的合金材质。 |
| `Materials/OuterHandle_PocketPainted.usda` | 四门外把手固定指槽使用的漆面配方。 |
| `Materials/Plastic_Black.usda` | 撑杆、车门内板等组合件共用的黑色塑料材质。 |
| `Materials/RearDoor_Marking.usda` | 两扇后门内饰的标记配方，使用后门专用标记贴图。 |
| `Materials/RearLamp_Optics.usda` | 原车身外部组合网格中尾灯光学细节的材质，连接光学法线图。 |
| `Materials/RearSeatBelt_ReleaseRed.usda` | 后排坐垫网格上安全带扣释放按钮的红色配方。 |
| `Materials/Seat_PerforatedBlack.usda` | 前后座椅共用的黑色打孔表面材质，连接打孔皮面法线图。 |
| `Materials/SeatBelt_Detail_11.usda` | 安全带 A 组的细节面组材质，11 是保留的源编号。 |
| `Materials/SeatBelt_Webbing.usda` | 安全带织带材质，连接织带法线图。 |
| `Materials/SignalLamp_EmitterOff.usda` | 转向灯等信号灯发光区域熄灭时的基线材质。 |
| `Materials/SteeringWheel_IlluminatedSymbol.usda` | 方向盘控制区可发光符号的材质。 |
| `Materials/SteeringWheel_LeatherBlack.usda` | 方向盘本体的黑色皮革材质，复用内饰皮革法线图。 |
| `Materials/SunVisor_CoverWarmGray.usda` | 左右遮阳板化妆镜盖的暖灰色材质。 |
| `Materials/SunVisor_HingeSleeve.usda` | 遮阳板铰链套专用材质，供具备独立铰链套面组的车型使用。 |
| `Materials/TailLamp_Backing.usda` | 尾灯灯壳中的背板材质。 |
| `Materials/TailLamp_RedEmitterOff.usda` | 尾灯红色发光面熄灭时的基线材质。 |
| `Materials/Tire_Rubber.usda` | 四轮共用的轮胎橡胶配方，连接轮胎法线图和遮蔽图。 |
| `Materials/Trim_PitchBlack.usda` | 轮圈及若干部件共用的深黑色细节材质。 |
| `Materials/WindowGlass.usda` | 前挡、后挡和四扇门窗共用的车窗玻璃材质。 |
| `Materials/WindowTrim_Black.usda` | 车窗黑边及部分车身、灯具相邻面组共用的深色材质。 |

### 贴图

| 路径 | 对应内容 |
| --- | --- |
| `Textures/BodyPaint_Occlusion.png` | 车身漆面的环境遮蔽图，保存局部遮蔽变化。 |
| `Textures/Carpet_BaseColor.png` | 地毯织物的底色图。 |
| `Textures/Dashboard_Marking_BaseColor_Emissive.png` | 仪表台透明标记图，供底色和发光输入。 |
| `Textures/DashboardScreen_BaseColor_Emissive.png` | 仪表台两种屏幕配方共用图，供底色和发光输入。 |
| `Textures/FrontDoor_Marking_BaseColor_Emissive.png` | 左右前门内饰标记共用图，供底色和发光输入。 |
| `Textures/Headliner_Fabric_Normal.png` | 顶衬和遮阳板织物的织纹法线图。 |
| `Textures/InteriorLeather_Normal.png` | 黑色内饰皮革法线图，座舱饰面和方向盘配方共用。 |
| `Textures/InteriorPlastic_Normal.png` | 黑色内饰塑料和浅色顶衬附件共用的表面法线图。 |
| `Textures/LicensePlate_BaseColor_Emissive.jpg` | 前后牌照图案的共用图，供底色和发光输入。 |
| `Textures/RearDoor_Marking_BaseColor_Emissive.png` | 左右后门内饰的标记图，供底色和发光输入。 |
| `Textures/RearLamp_Optics_Normal.png` | 尾灯光学面微小凹凸的法线图。 |
| `Textures/Seat_PerforatedLeather_Normal.png` | 前后座椅打孔皮面的法线图。 |
| `Textures/SeatBelt_Webbing_Normal.png` | 安全带织带细纹的法线图。 |
| `Textures/Tire_Normal.png` | 轮胎花纹与表面细节的法线图。 |
| `Textures/Tire_Occlusion.png` | 轮胎橡胶材质的环境遮蔽图。 |

### 独立动画

| 路径 | 对应内容 |
| --- | --- |
| `Animations/FrontWiper_LWipe.usda` | 左前雨刮扫掠动作，包含主轴、刮臂和刮片的协调轨迹。 |
| `Animations/FrontWiper_RWipe.usda` | 右前雨刮扫掠动作，包含主轴、刮臂和刮片的协调轨迹。 |
| `Animations/Glass_FLLower.usda` | 左前窗下降轨迹，记录玻璃相对左前门的位移和旋转。 |
| `Animations/Glass_FRLower.usda` | 右前窗下降轨迹，记录玻璃相对右前门的位移和旋转。 |
| `Animations/Glass_RLLower.usda` | 左后窗下降轨迹，包含下移、倾转和对后轮拱的让位。 |
| `Animations/Glass_RRLower.usda` | 右后窗下降轨迹，包含下移、倾转和对后轮拱的让位。 |
| `Animations/HatchOpen.usda` | 尾门由关闭到开启的动作，包含左右撑杆随动。 |
| `Animations/HatchClose.usda` | 尾门由开启到关闭的动作，包含左右撑杆随动。 |
| `Animations/HoodOpen.usda` | 前盖由关闭到开启的动作，包含前盖、撑杆和相关支架的轨迹。 |
| `Animations/HoodClose.usda` | 前盖由开启到关闭的动作，包含前盖、撑杆和相关支架的轨迹。 |
