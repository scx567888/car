# 汽车 USD 目录规范

本文是汽车 USD 资产的唯一命名与组织规范，定义整车入口、标准部件标识、USD 文件与 Prim 命名、材质、贴图、动画、功能灯光通道及交互操作。

**本规范不定义通用的部件父级树，也不规定每台车必须具备哪些部件。**

每台车的实际模型结构由该车的 USD Stage 决定；该车的实车参数、模型量测、部件绑定、灯光绑定和游戏调校由车型根目录的 `Vehicle.json` 记录。`Vehicle.schema.json` 继续只负责验证 `Vehicle.json` 的数据结构。

## 1. USD 文件夹结构

```text
USD/
├── Vehicle.usda
├── Parts/
├── Materials/
├── Textures/
└── Animations/
```

| 路径 | 职责 |
| --- | --- |
| `Vehicle.usda` | 整车 USD 入口。组合该车实际使用的零件、材质、贴图和具名动作；场景根 Prim 固定为 `/Vehicle`。 |
| `Parts/` | 零件、总成、安装实例和共享几何文件。目录平铺；实际场景层级由 `Vehicle.usda` 中的 Prim 组织。 |
| `Materials/` | 可复用的 USD 材质定义。一个文件可以定义一个明确的材质配方，并由多个零件引用。 |
| `Textures/` | 材质使用的贴图图片。材质通过相对路径引用贴图。 |
| `Animations/` | 独立动作文件。一份 USDA 表示一段具名动作；一个动作可以同时包含多个 Prim 的轨迹。 |

文件目录保持平铺；不要为了模仿汽车的物理结构而把文件嵌套成多层目录。文件位置与 USD Stage 内的 Prim 层级是两个不同概念。

## 2. 命名总则

### 2.1 字符与分隔符

- 文件名、Prim 名称、标准 Part ID 使用 ASCII 英文字母、数字和下划线 `_`。
- **所有名称分隔符统一使用下划线 `_`。** 不使用空格、连字符 `-` 或句点 `.` 作为 USD 文件名、Prim 名称或 Part ID 的分隔符。
- 专业复合术语使用清晰、稳定的英文词组；词组之间用下划线分隔，例如 `Front_Bumper_Cover`、`Door_FL_Outer_Panel`、`Brake_Caliper_FL`。
- 位置码放在名称末尾，例如 `Wheel_FL`、`Headlamp_L`、`Seat_Assembly_R1L`。
- 文件扩展名使用小写，例如 `.usda`、`.png`、`.jpg`。
- 名称应表达部件的行业用途，不使用来源软件的临时名称、网格序号或含义不明的缩写。只有来源面组编号确实需要保留时，才作为明确的来源标识，例如 `Detail_07`。

### 2.2 位置码与占位符

位置始终以驾驶员面向车头为准。标准位置码如下：

| 占位符 | 允许值 | 含义 |
| --- | --- | --- |
| `corner` | `FL`、`FR`、`RL`、`RR` | 左前、右前、左后、右后四个车轮角位 |
| `side` | `L`、`R` | 左侧、右侧 |
| `axle` | `F`、`R` | 前轴、后轴 |
| `row` | `R1`、`R2`、`R3` | 第一排、第二排、第三排座椅 |
| `seat` | `R1L`、`R1C`、`R1R`、`R2L`、`R2C`、`R2R`、`R3L`、`R3C`、`R3R` | 按排和座位位置标识单个座椅 |
| `pillar` | `AL`、`AR`、`BL`、`BR`、`CL`、`CR`、`DL`、`DR` | A、B、C、D 柱左右侧 |

在标准 Part ID 中使用明确的占位符，不使用含义不清的通用 `{slot}`：

- `{corner}`：四个车轮角位，取 `FL`、`FR`、`RL`、`RR`。
- `{side}`：左右侧，取 `L`、`R`。
- `{axle}`：前后轴，取 `F`、`R`。
- `{row}`：座椅排，取 `R1`、`R2`、`R3`。
- `{seat}`：单座椅位置，取 `R1L` 等完整座位码。
- `{pillar}`：车柱位置，取 `AL` 至 `DR`。
- `{lamp_id}`：灯具实例的标准 Part ID。
- `{purpose}`：挂点所服务的明确功能，例如 `LowBeam_L`。

占位符只用于规范模板，实际文件名和 Prim 名称必须替换为具体位置或用途，不得保留花括号。

### 2.3 Part ID、文件名与 Prim 路径

这三者承担不同职责，不要求字符串完全相同，但必须能明确对应：

| 名称 | 用途 | 示例 |
| --- | --- | --- |
| 标准 Part ID | 跨车型稳定识别某类部件或功能对象；由本规范词典定义 | `Door_Window_Glass_FL` |
| USD 文件名 | 保存一个零件、总成、安装实例或共享网格 | `Parts/Door_FL_Glass.usda` |
| USD Prim 路径 | 标识该零件在某台车组合后 Stage 中的实际位置 | `/Vehicle/Bodywork/Door_FL/Door_FL_Glass` |

默认约定：

1. 独立零件文件的根 Prim 与文件基名同名。
2. 需要单独绑定或运动的部件必须有稳定、唯一的 Prim 路径。
3. `Vehicle.json` 的 `model.parts` 使用标准 Part ID 作为键，并通过 `path` 指向该车实际的导入后 Prim 路径。标准 Part ID 与实际 Prim 名称不同时，由该绑定明确对应。
4. 一个标准 Part ID 不意味着必须有一个独立 USDA 文件。它可以对应独立 Prim、总成中的子 Prim、共享几何实例、材质面组或功能挂点。
5. `Vehicle.usda` 的场景根固定为 `/Vehicle`，不随车型目录名或 USD 文件名改变。

### 2.4 总成、子件、共享几何与重复实例

- 总成名称表达完整功能或装配用途，例如 `Door_FL`、`Headlamp_L`、`Outside_Rearview_Mirror_L`。
- 子件名称表达实际部件用途，例如 `Door_FL_Glass`、`Door_FL_Interior_Handle`、`Headlamp_L_Emitter`。
- 只承载本体几何、没有独立语义或绑定需求的子节点可以命名为 `Mesh`。
- 被多个安装实例复用的几何使用 `_SharedMesh` 后缀，例如 `Front_Door_Glass_SharedMesh`。各安装实例仍需分别保存自己的位置、变换和材质绑定。
- 同一位置存在多个相同用途的实例时，使用稳定序号 `_01`、`_02`，例如 `Liftgate_Support_Strut_L_01`。序号只用于区分同类实例，不代替部件语义。
- 灯具子件统一使用 `_Housing`、`_Lens`、`_Reflector`、`_Emitter` 后缀。例如 `Headlamp_L_Emitter`。不得使用 `.LampEmitter` 这类句点分隔形式。

### 2.5 材质与贴图

- 材质按用途和配方命名，格式为 `<用途>_<外观或变体>`，例如 `BodyPaint_Green.usda`、`LampLens_Clear.usda`、`BrakeRotor_Metal.usda`。
- 贴图按用途和通道命名，例如 `BodyPaint_Occlusion.png`、`Tire_Normal.png`、`Dashboard_Marking_BaseColor_Emissive.png`。
- 通道名称统一使用 `BaseColor`、`Normal`、`Occlusion`、`Roughness`、`Metallic`、`Emissive`、`Opacity`。
- 同一张图片供多个输入使用时，文件名写明实际通道组合；扩展名必须与图片编码一致。
- 材质名称描述材质配方，不描述它当前挂在哪个 Prim 下。一个材质可以被多个零件引用。

### 2.6 动画文件与动作命名

独立动画文件统一使用 `<目标部件或系统>_<动作>.usda`，分隔符使用下划线：

| 规范文件名 | 含义 |
| --- | --- |
| `Hood_Open.usda` | 前盖开启 |
| `Hood_Close.usda` | 前盖关闭 |
| `Liftgate_Open.usda` | 尾门开启 |
| `Liftgate_Close.usda` | 尾门关闭 |
| `Door_Glass_FL_Lower.usda` | 左前门窗下降 |
| `Front_Wiper_L_Wipe.usda` | 左前雨刮扫掠 |

每条轨迹必须指向组合后 Stage 中存在的目标 Prim，并记录需要的变换属性与关键帧。一个动作可以同时驱动多个部件，例如尾门动作同时包含尾门和左右撑杆的轨迹。

当前 v3 `Vehicle.json` 的 `model.joints` 键仍采用 `Door_FL.Open` 这种 `PartID.Operation` 形式；其中的句点是现有 JSON 协议的键语法，不是 USD 文件名或 Prim 命名规则。本规范不擅自改变该 v3 键格式。USD 文件名、Prim 名称和标准 Part ID 仍统一使用下划线。

### 2.7 源节点、辅助节点与挂点

- 来源软件导入、尚未赋予标准语义的临时节点统一使用 `Src_` 前缀，例如 `Src_Mesh_001`。源节点名称必须匹配 `^Src_[A-Za-z0-9_]+$`。
- 项目制作中新增、重建或仅用于辅助结构的几何节点使用 `Aux_` 前缀，并在后面写明实际用途，例如 `Aux_Charge_Port_Hinge_Arm`、`Aux_Door_Handle_Linkage_FL`。`Aux_` 表示项目辅助资产，不代表汽车行业中的实体部件类别。
- 现有 `X_` 前缀属于历史临时标记，不作为新资产命名。迁移时根据实际用途改为标准 Part ID 或 `Aux_` 名称，不保留含义不明的 `X_`。
- 功能定位节点使用 `Mount_<purpose>`，例如 `Mount_LowBeam_L`。它是非渲染挂点，不应伪装成实体零件。
- 只承载本体几何且不需要独立语义的子节点可以使用 `Mesh`。
- 完成识别和整理后，正式节点改用本规范的标准名称；原始来源信息通过 USD 元数据或车型 `README.md` 留存。
- 不得把源网格编号直接当作标准部件名称。只有无法进一步确认用途的历史面组，才允许在用途名后保留来源编号，并在资产清单中说明。

### 2.8 路径引用与大小写

- 车型目录中的 USD 主入口固定为 `USD/Vehicle.usda`；`Vehicle.json` 的 `model.file` 对 USD 车型填写相对于车型目录根目录的 `USD/Vehicle.usda`。
- 本规范中的 `Parts/...`、`Materials/...`、`Textures/...`、`Animations/...` 路径均相对于 `USD/` 目录。
- 目录名和文件名严格区分大小写，统一使用 `USD/`，不得混用 `usd/`、`Usd/`。
- USD 层文件、贴图和其他资产引用必须使用可解析的相对路径；移动或重命名资产时，应同步更新所有 USD 引用和 `Vehicle.json` 中的路径。
- 场景节点路径以 `/Vehicle` 为根；文件系统路径与 Prim 路径不得混写。

## 3. 标准部件命名词典

本节吸收原 `vehicle.parts.v3.json` 中的部件 ID 和中文语义，作为跨车型唯一的标准命名词典。它只定义**名称和语义**，不定义部件必须存在、必须运动或必须挂在哪个父级下。

- `规范 Part ID` 是新建或迁移后应采用的名称。
- `旧 v3 ID` 仅用于识别现有 `Vehicle.json` 中的旧键；不是新资产命名建议。
- 表中的容器和技术节点不是实车 BOM 零件，不得把它们解释为固定物理父级。
- 每台车只登记实际存在或需要绑定的部件；没有的部件不需要在 USD 中创建空节点。

### 场景根节点与组织节点

| 规范 Part ID | 旧 v3 ID（迁移别名） | 部件语义 |
| --- | --- | --- |
| `Vehicle` | — | 整车 USD 场景根节点。 |
| `Bodywork` | — | 车身模型的组织容器；不是对实车结构父级的强制定义。 |
| `Body_Shell` | `BodyShell` | 固定车身主体与外覆盖件的模型总成（body shell）。 |
| `Wheel_Assemblies` | `WheelVisuals` | 车轮分支的场景组织节点；不是实体零件。 |
| `Brake_Assemblies` | `BrakeVisuals` | 制动轮端分支的场景组织节点；不是实体零件。 |
| `Shared_Source_Geometry` | `SourceShared` | 跨多个安装实例复用的源几何组织节点。 |
| `Functional_Anchors` | `Anchors` | 功能定位挂点的组织节点。 |
| `Interior` | — | 座舱模型的组织容器。 |
| `Underbody` | — | 底盘、下车体与动力舱可见模型的组织容器。 |
| `Body_Frame` | `Frame` | 车架或底板总成。 |
| `Roof_Panel` | `Roof` | 车顶外板或车顶总成。 |

### 车身外覆盖件与外饰

| 规范 Part ID | 旧 v3 ID（迁移别名） | 部件语义 |
| --- | --- | --- |
| `Front_Bumper_Cover` | `FrontBumper` | 前保险杠外罩（bumper cover / fascia），不等同于保险杠加强梁。 |
| `Rear_Bumper_Cover` | `RearBumper` | 后保险杠外罩（bumper cover / fascia），不等同于保险杠加强梁。 |
| `Front_Bumper_Reinforcement` | `FrontBumperBeam` | 前保险杠加强梁（bumper reinforcement）。 |
| `Rear_Bumper_Reinforcement` | `RearBumperBeam` | 后保险杠加强梁（bumper reinforcement）。 |
| `Front_Bumper_Energy_Absorber` | `FrontCrashAbsorber` | 前保险杠吸能块（energy absorber）。 |
| `Rear_Bumper_Energy_Absorber` | `RearCrashAbsorber` | 后保险杠吸能块（energy absorber）。 |
| `Front_Fender_{side}` | `FrontFender_{slot}` | 前翼子板。 |
| `Quarter_Panel_{side}` | `RearQuarter_{slot}` | 后侧围外板／后翼子板（quarter panel）。 |
| `Rocker_Panel_Trim_{side}` | `SideSkirt_{slot}` | 外门槛饰板／侧裙饰条（rocker panel molding）。 |
| `Wheel_Arch_Molding_{corner}` | `WheelArchTrim_{slot}` | 轮拱饰条／轮眉（wheel-arch molding）。 |
| `Wheelhouse_Liner_{corner}` | `WheelArchLiner_{slot}` | 轮罩内衬（wheelhouse liner）。 |
| `Front_Grille` | `Grille` | 前格栅。 |
| `Rear_Diffuser` | `RearDiffuser` | 后扩散器或后下饰板；按实际造型和功能命名。 |
| `Rear_Spoiler` | `Spoiler` | 后扰流板／尾翼。 |
| `Roof_Rail_{side}` | `RoofRail_{slot}` | 车顶行李架纵轨。 |
| `Front_Emblem` | `FrontBadge` | 前部品牌徽标／车标。 |
| `Rear_Emblem` | `RearBadge` | 后部品牌徽标／车标。 |
| `Front_License_Plate` | `FrontPlate` | 前牌照及牌照底座。 |
| `Rear_License_Plate` | `RearPlate` | 后牌照及牌照底座。 |
| `Underbody_Shield` | `Undertray` | 底部护板／下车体防护板（underbody shield）。 |
| `Door_Opening_Trim_{side}` | `DoorOpeningTrim_{slot}` | 车门开口饰板、门槛饰板或门框饰条；按实际部件细分。 |

### 车门、前盖、尾门与加注口

| 规范 Part ID | 旧 v3 ID（迁移别名） | 部件语义 |
| --- | --- | --- |
| `Door_{corner}` | `Door_{slot}` | 车门总成及其开合运动接口。 |
| `Door_Outer_Panel_{corner}` | `DoorSkin_{slot}` | 车门外板（door outer panel / door skin）。 |
| `Door_Trim_Panel_{corner}` | `DoorInnerTrim_{slot}` | 车门内饰板（door trim panel）；不要与车门内板／门壳混为一谈。 |
| `Exterior_Door_Handle_Assembly_{corner}` | `DoorHandleOuterAssembly_{slot}` | 外门把手总成，可包含固定指槽、活动把手及连接件。 |
| `Exterior_Door_Handle_Recess_{corner}` | `DoorHandlePocket_{slot}` | 外门把手固定凹槽／指槽（handle recess）。 |
| `Exterior_Door_Handle_{corner}` | `DoorHandleOuter_{slot}` | 外门把手活动件。 |
| `Interior_Door_Handle_{corner}` | `DoorHandleInner_{slot}` | 内门把手。 |
| `Door_Weatherstrip_{corner}` | `DoorSeal_{slot}` | 车门密封条（door weatherstrip）。 |
| `Door_Hinge_{corner}` | `DoorHinge_{slot}` | 车门铰链。 |
| `Door_Check_Strap_{corner}` | `DoorCheck_{slot}` | 车门限位器／限位拉杆（door check strap）。 |
| `Door_Window_Glass_{corner}` | `Glass_{slot}` | 车门升降玻璃／车门窗玻璃。 |
| `Door_Fixed_Glass_{corner}` | `DoorFixedGlass_{slot}` | 车门固定玻璃或固定三角窗。 |
| `Hood` | — | 发动机舱盖／前盖（hood）。 |
| `Hood_Outer_Panel` | `HoodSkin` | 前盖外板。 |
| `Hood_Inner_Panel` | `HoodInner` | 前盖内板、内衬或隔音层。 |
| `Hood_Hinge_{side}` | `HoodHinge_{slot}` | 前盖铰链。 |
| `Hood_Support_Strut_{side}` | `HoodStrut_{slot}` | 前盖支撑杆／气弹簧（hood support strut）。 |
| `Hood_Latch` | `HoodLatch` | 前盖锁扣。 |
| `Front_Compartment` | `EngineBay` | 前舱可见总成区域；名称不暗示车辆一定具有内燃机。 |
| `Frunk_Tub` | `FrunkTub` | 前备厢内槽（frunk tub）。 |
| `Liftgate` | `Hatch` | 尾门／举升门总成（liftgate）；本规范统一采用 Liftgate 作为标准名称。 |
| `Liftgate_Outer_Panel` | `HatchSkin` | 尾门外板。 |
| `Liftgate_Trim_Panel` | `HatchInnerTrim` | 尾门内饰板。 |
| `Liftgate_Hinge_{side}` | `HatchHinge_{slot}` | 尾门铰链。 |
| `Liftgate_Support_Strut_{side}` | `HatchStrut_{slot}` | 尾门支撑杆／气弹簧（liftgate support strut）。 |
| `Liftgate_Latch` | `HatchLatch` | 尾门锁扣。 |
| `Luggage_Compartment_Trim` | `CargoTrim` | 行李厢内饰／侧围饰板。 |
| `Luggage_Compartment_Floor` | `CargoFloor` | 行李厢地板。 |
| `Charge_Port_Door` | `ChargePortDoor` | 充电口盖。 |
| `Charging_Inlet` | `ChargePort` | 车辆充电接口／充电插座（charging inlet）。 |
| `Fuel_Filler_Door` | `FuelDoor` | 燃油加注口盖。 |
| `Fuel_Filler_Neck` | `FuelFiller` | 燃油加注管口／加注颈管。 |

### 玻璃、雨刮与后视镜

| 规范 Part ID | 旧 v3 ID（迁移别名） | 部件语义 |
| --- | --- | --- |
| `Windshield` | `Glass_Windshield` | 前挡风玻璃（windshield）。 |
| `Rear_Window_Glass` | `Glass_Rear` | 后挡风玻璃／后窗玻璃（rear window glass）。 |
| `Quarter_Window_Glass_{side}` | `QuarterGlass_{slot}` | 后侧固定窗／后侧角窗（quarter window）。 |
| `Fixed_Sunroof_Glass` | `Glass_SunroofFixed` | 固定天窗玻璃。 |
| `Sunroof_Glass` | `Glass_Sunroof` | 可开启／可移动天窗玻璃。 |
| `Sunroof_Sunshade` | `Sunshade` | 天窗遮阳帘。 |
| `Front_Wiper_System` | `FrontWipers` | 前风挡雨刮系统／总成组。 |
| `Front_Wiper_{side}` | `FrontWiper_{slot}` | 单侧前雨刮总成。 |
| `Front_Wiper_Arm_{side}` | `FrontWiperArm_{slot}` | 前雨刮刮臂。 |
| `Front_Wiper_Blade_{side}` | `FrontWiperBlade_{slot}` | 前雨刮刮片。 |
| `Rear_Wiper` | `RearWiper` | 后雨刮总成。 |
| `Rear_Wiper_Arm` | `RearWiperArm` | 后雨刮刮臂。 |
| `Rear_Wiper_Blade` | `RearWiperBlade` | 后雨刮刮片。 |
| `Windshield_Washer_Nozzle_{side}` | `WasherNozzle_{slot}` | 风挡玻璃清洗喷嘴。 |
| `Outside_Rearview_Mirror_{side}` | `Mirror_{slot}` | 外后视镜总成（outside rearview mirror）。 |
| `Outside_Mirror_Base_{side}` | `MirrorBase_{slot}` | 外后视镜底座／安装座。 |
| `Outside_Mirror_Housing_{side}` | `MirrorHead_{slot}` | 外后视镜壳体／可折叠镜头（mirror housing）。 |
| `Outside_Mirror_Cover_{side}` | `MirrorCap_{slot}` | 外后视镜外盖／镜壳饰盖。 |
| `Outside_Mirror_Glass_{side}` | `MirrorGlass_{slot}` | 外后视镜镜片。 |
| `Inside_Rearview_Mirror` | `InteriorMirror` | 车内后视镜（inside rearview mirror）。 |

### 车轮、制动、悬架与动力总成

| 规范 Part ID | 旧 v3 ID（迁移别名） | 部件语义 |
| --- | --- | --- |
| `Wheel_{corner}` | `Wheel_{slot}` | 每个车轮角位的车轮总成。 |
| `Tire_{corner}` | `Tire_{slot}` | 轮胎。 |
| `Wheel_Rim_{corner}` | `Rim_{slot}` | 车轮轮辋（wheel rim）。 |
| `Wheel_Center_Cap_{corner}` | `CenterCap_{slot}` | 车轮中心盖／轮毂盖。 |
| `Wheel_Fasteners_{corner}` | `WheelFasteners_{slot}` | 车轮紧固件（螺母或螺栓，按车型实际配置）。 |
| `Tire_Valve_Stem_{corner}` | `ValveStem_{slot}` | 轮胎气门嘴／气门杆。 |
| `Wheel_End_Frame_{corner}` | `BrakeCarrier_{slot}` | 非旋转轮端参考坐标节点；这是模型运动框架，不应误称为实体制动托架。 |
| `Steering_Knuckle_{corner}` | `Knuckle_{slot}` | 转向节／转向节总成（steering knuckle）。 |
| `Brake_Caliper_{corner}` | `Caliper_{slot}` | 制动卡钳（brake caliper）。 |
| `Brake_Dust_Shield_{corner}` | `DustShield_{slot}` | 制动防尘罩／防溅罩（brake dust shield）。 |
| `Brake_Hose_{corner}` | `BrakeHose_{slot}` | 制动软管。 |
| `Wheel_Rotation_Frame_{corner}` | `HubRotor_{slot}` | 随车轮旋转的轮端参考节点；这是模型运动框架，不是独立实体零件名称。 |
| `Wheel_Hub_Flange_{corner}` | `HubFlange_{slot}` | 轮毂法兰。 |
| `Brake_Rotor_{corner}` | `BrakeDisc_{slot}` | 制动盘（brake rotor / brake disc）。 |
| `Brake_Drum_{corner}` | `BrakeDrum_{slot}` | 制动鼓。 |
| `Suspension_Display_Assembly` | `SuspensionDisplay` | 用于外观展示的悬架模型总成；不代表完整可驾驶悬架。 |
| `Suspension_Assembly_{corner}` | `Suspension_{slot}` | 单个车轮角位的悬架分组／总成。 |
| `Suspension_Spring_{corner}` | `Spring_{slot}` | 悬架弹簧；若确认是螺旋弹簧，可使用 Coil_Spring。 |
| `Shock_Absorber_{corner}` | `Damper_{slot}` | 减振器／避震器（shock absorber）。 |
| `Shock_Absorber_Body_{corner}` | `DamperBody_{slot}` | 减振器筒体。 |
| `Shock_Absorber_Rod_{corner}` | `DamperRod_{slot}` | 减振器活塞杆。 |
| `Lower_Control_Arm_{corner}` | `LowerArm_{slot}` | 下控制臂（lower control arm）。 |
| `Upper_Control_Arm_{corner}` | `UpperArm_{slot}` | 上控制臂（upper control arm）。 |
| `Steering_Tie_Rod_{corner}` | `TieRod_{slot}` | 转向横拉杆／转向拉杆（tie rod）。 |
| `Stabilizer_Link_{corner}` | `AntiRollLink_{slot}` | 稳定杆连杆（stabilizer link）。 |
| `Stabilizer_Bar_{axle}` | `AntiRollBar_{slot}` | 横向稳定杆／防倾杆（stabilizer bar / anti-roll bar）。 |
| `Subframe_{axle}` | `Subframe_{slot}` | 前／后副车架。 |
| `Rear_Axle_Beam` | `RearAxleBeam` | 后桥梁；只有确认结构为扭力梁时才命名为 torsion beam axle。 |
| `Steering_Rack` | `SteeringRack` | 齿条式转向机／转向齿条总成（steering rack）。 |
| `Drive_Half_Shaft_{corner}` | `HalfShaft_{slot}` | 驱动半轴（drive half-shaft）。 |
| `Propeller_Shaft` | `PropShaft` | 传动轴／螺旋传动轴（propeller shaft）。 |
| `Engine` | — | 发动机总成或发动机外观模型。 |
| `Traction_Motor_{axle}` | `DriveMotor_{slot}` | 驱动电机／牵引电机。 |
| `Transmission` | `Gearbox` | 变速器；纯电车型可指集成减速器（reduction gearbox）。 |
| `Traction_Battery_Pack` | `BatteryPack` | 动力电池包（traction battery pack）。 |
| `Fuel_Tank` | `FuelTank` | 燃油箱。 |

### 座舱与驾驶控制

| 规范 Part ID | 旧 v3 ID（迁移别名） | 部件语义 |
| --- | --- | --- |
| `Instrument_Panel` | `Dashboard` | 仪表板总成（instrument panel），不是单指仪表显示屏。 |
| `Instrument_Cluster` | `InstrumentCluster` | 仪表总成／驾驶员仪表显示模块。 |
| `Center_Display` | `CenterDisplay` | 中控显示屏。 |
| `Center_Console` | `CenterConsole` | 中央控制台／中央通道。 |
| `HVAC_Control_Panel` | `HVACControls` | 空调与暖通控制面板（HVAC control panel）。 |
| `Air_Vent_Assembly` | `AirVents` | 空调出风口总成。 |
| `Glove_Box` | `GloveBox` | 手套箱／杂物箱。 |
| `Center_Armrest` | `CenterArmrest` | 中央扶手。 |
| `Headliner` | — | 顶棚内饰／顶衬。 |
| `Floor_Carpet` | `Carpet` | 地毯／地毯总成。 |
| `Cabin_Floor_Panel` | `CabinFloor` | 座舱地板面板。 |
| `Steering_Column` | `SteeringColumn` | 转向柱总成。 |
| `Steering_Wheel` | `SteeringWheel` | 方向盘。 |
| `Turn_Signal_Stalk` | `TurnSignalStalk` | 转向灯拨杆。 |
| `Wiper_Switch_Stalk` | `WiperStalk` | 雨刮控制拨杆。 |
| `Paddle_Shifter_{side}` | `ShiftPaddle_{slot}` | 换挡拨片。 |
| `Gear_Selector` | `Shifter` | 换挡杆／电子挡位选择器（gear selector）。 |
| `Parking_Brake_Control` | `ParkingBrakeControl` | 驻车制动控制件；可为手柄、踏板或电子开关。 |
| `Pedal_Assembly` | `PedalSet` | 驾驶员踏板总成。 |
| `Accelerator_Pedal` | `AcceleratorPedal` | 加速踏板。 |
| `Brake_Pedal` | `BrakePedal` | 制动踏板。 |
| `Clutch_Pedal` | `ClutchPedal` | 离合器踏板。 |
| `Driver_Footrest` | `DeadPedal` | 驾驶员左脚休息踏板（footrest）。 |
| `Seat_Assembly_{seat}` | `Seat_{slot}` | 单座椅总成。 |
| `Seat_Backrest_{seat}` | `SeatBack_{slot}` | 座椅靠背（seat back / backrest）。 |
| `Seat_Cushion_{seat}` | `SeatCushion_{slot}` | 座椅坐垫（seat cushion）。 |
| `Head_Restraint_{seat}` | `Headrest_{slot}` | 头部约束装置／头枕（head restraint）。 |
| `Seat_Track_{seat}` | `SeatRail_{slot}` | 座椅滑轨／座椅调节导轨（seat track）。 |
| `Bench_Seat_Assembly_{row}` | `SeatBench_{slot}` | 整排长座椅总成（bench seat）。 |
| `Bench_Seat_Backrest_{row}` | `BenchBack_{slot}` | 整排座椅靠背。 |
| `Bench_Seat_Cushion_{row}` | `BenchCushion_{slot}` | 整排座椅坐垫。 |
| `Bench_Seat_Armrest_{row}` | `BenchArmrest_{slot}` | 整排座椅中央扶手。 |
| `Seat_Belt_{seat}` | `Seatbelt_{slot}` | 座椅安全带。 |
| `Seat_Belt_Buckle_{seat}` | `BeltBuckle_{slot}` | 安全带锁扣。 |
| `Sun_Visor_{side}` | `SunVisor_{slot}` | 遮阳板。 |
| `Assist_Grip_{corner}` | `GrabHandle_{slot}` | 车内辅助扶手／顶棚拉手（assist grip）。 |
| `Pillar_Trim_{pillar}` | `PillarTrim_{slot}` | A／B／C／D 柱内饰板。 |

### 灯具与反光装置

| 规范 Part ID | 旧 v3 ID（迁移别名） | 部件语义 |
| --- | --- | --- |
| `Headlamp_{side}` | `HeadLamp_{slot}` | 前照灯总成（headlamp）。 |
| `Outer_Tail_Lamp_{side}` | `TailOuter_{slot}` | 外侧尾灯总成。 |
| `Inner_Tail_Lamp_{side}` | `TailInner_{slot}` | 内侧尾门灯总成。 |
| `Rear_Light_Bar` | `TailBar` | 后部贯穿灯带／尾灯灯带。 |
| `Center_High_Mounted_Stop_Lamp` | `HighStopLamp` | 中置高位制动灯（center high-mounted stop lamp, CHMSL）。 |
| `Front_Fog_Lamp_{side}` | `FrontFogLamp_{slot}` | 前雾灯总成。 |
| `Rear_Fog_Lamp_{side}` | `RearFogLamp_{slot}` | 后雾灯总成。 |
| `Daytime_Running_Lamp_{side}` | `FrontDayLamp_{slot}` | 日间行车灯（daytime running lamp, DRL）。 |
| `Front_Turn_Signal_Lamp_{side}` | `FrontTurnLamp_{slot}` | 前转向信号灯。 |
| `Side_Turn_Signal_Lamp_{side}` | `SideTurnLamp_{slot}` | 侧转向信号灯。 |
| `Reversing_Lamp_{side}` | `ReverseLamp_{slot}` | 倒车灯／后退灯（reversing lamp / back-up lamp）。 |
| `License_Plate_Lamp_{side}` | `PlateLamp_{slot}` | 牌照灯（license plate lamp）。 |
| `Puddle_Lamp_{side}` | `CourtesyLamp_{slot}` | 照地迎宾灯／门下迎宾灯（puddle lamp）。 |
| `Interior_Lamp` | `CabinLamp` | 座舱照明灯／阅读灯。 |
| `Luggage_Compartment_Lamp` | `CargoLamp` | 行李厢照明灯。 |
| `Ambient_Lighting` | `AmbientLamp` | 车内氛围照明。 |
| `Rear_Reflex_Reflector_{side}` | `RearReflector_{slot}` | 后反射器（rear reflex reflector），不是发光灯具。 |
| `{lamp_id}_Lens` | `{lampId}.LampLens` | 灯具透镜／外罩。 |
| `{lamp_id}_Reflector` | `{lampId}.LampReflector` | 灯具反射器／反光碗。 |
| `{lamp_id}_Emitter` | `{lampId}.LampEmitter` | 灯具发光面／发光器。 |
| `{lamp_id}_Housing` | `{lampId}.LampHousing` | 灯具壳体。 |
| `Mount_{purpose}` | `Mount_{id}` | 功能挂点／定位锚点；名称应体现用途。 |
| `Liftgate_Upper_Section` | `HatchUpper` | 分体尾门上段。 |
| `Liftgate_Lower_Section` | `HatchLower` | 分体尾门下段。 |
| `Split_Tailgate_L` | `Hatch_L` | 左侧对开式尾门。 |
| `Split_Tailgate_R` | `Hatch_R` | 右侧对开式尾门。 |
| `Rear_Fog_Lamp_C` | `RearFogLamp_C` | 中央后雾灯。 |
| `Reversing_Lamp_C` | `ReverseLamp_C` | 中央倒车灯。 |
| `License_Plate_Lamp_C` | `PlateLamp_C` | 中央牌照灯。 |

## 4. 场景层级、装配与部件关系

### 4.1 Prim 父子关系不等于汽车物理父子关系

USD Prim 层级是一棵场景命名树，主要用于场景组织、组合、局部坐标和变换继承。它**不等于**汽车的物理装配树、零件 BOM，也不代表一个部件在实车上只有一个功能或安装关联。

因此：

- 本规范不提供通用 `parents` 列表，也不规定 `Headlamp` 必须属于 `Body_Shell`、`Front_Bumper_Cover` 或其他固定父级。
- 同一类部件在不同车型上的实际安装位置可能不同；即使同一车型，外观几何、安装支架和动画参考节点也可能采用不同的场景组织方式。
- USD 中每个 Prim 在命名树中只有一个直接父级，但实车零件可能与多个结构、功能或系统有关联。不要把多重功能关联伪装成多个物理父级。
- 只有当变换继承或动画驱动确实需要时，才把 Prim 放在对应的运动参考节点之下。纯粹的物理安装关系不应自动变成 USD 变换父子关系。
- 共享几何应通过引用或实例化复用；每个安装实例保留独立的 Xform 和实际场景路径。

### 4.2 以运动归属决定变换结构，而不是以部件类别决定父级

例如同一类灯具可能有不同的运动归属：

- 固定在车身上的前照灯，随车身保持静止。
- 安装在尾门上的内侧尾灯，随尾门开启。
- 安装在外后视镜镜头上的侧转向灯，随镜头折叠。
- 安装在固定车身上的外侧尾灯，不随尾门运动。

它们都属于灯具，但不能因此规定相同的 Prim 父级。每台车应根据真实模型、变换继承和动画目标建立自己的场景结构。

### 4.3 Vehicle.json 与 USD 的分工

- USD 保存实际模型节点、文件组合、材质绑定、变换层级和动画轨迹。
- `Vehicle.json` 的 `model.parts` 将稳定 Part ID 映射到该车实际导入后的 Prim 路径，并记录模型表示状态。
- `state = separate` 表示有独立绑定对象；`shared` 表示该部件由其他绑定对象提供或共享；`material` 表示部件由同一网格的材质面组表达；`anchor` 表示非渲染功能挂点；`absent`、`unknown`、`notApplicable` 分别表示模型缺项、信息未确认或当前配置不适用。
- `owner` 表示数据或几何的提供者，不应被解释为通用的物理父级规则。
- 实际运动由 USD 的变换层级、动画轨迹和 `Vehicle.json` 的 `model.joints` 共同表达。不要再为每个部件维护一份通用 `motion` 分类。
- 部件是否存在是单车事实，不是跨车型词典的强制要求。由该车的 `Vehicle.json` 如实记录，不在全局词典中维护 `presence`。

## 5. 标准灯光功能 ID

灯具实体、发光几何和灯光功能是三个不同概念：

- 灯具实体是实际安装的部件，例如 `Headlamp_L`、`Outer_Tail_Lamp_R`。
- 发光几何是灯具内部可被定位的发光面，例如 `Headlamp_L_Emitter`。
- 灯光功能 ID 表示车辆功能通道，例如 `LowBeam_L`、`RearFog_R`。

一个灯具可以承载多个功能；一个功能也可以驱动多个发光面。灯具在 USD 中的实际安装位置和变换归属由该车的 USD 结构决定，不由灯光通道 ID 推断。

以下功能 ID 跨车型统一使用，保持大小写和下划线：

| 功能组 | 标准通道 ID |
| --- | --- |
| 前照灯 | `LowBeam_L`、`LowBeam_R`、`HighBeam_L`、`HighBeam_R` |
| 日间行车灯与前位置灯 | `DaytimeRunning_L`、`DaytimeRunning_R`、`FrontPosition_L`、`FrontPosition_R` |
| 前、侧转向灯 | `FrontIndicator_L`、`FrontIndicator_R`、`SideIndicator_L`、`SideIndicator_R` |
| 后位置灯与后转向灯 | `RearPosition_L`、`RearPosition_R`、`RearIndicator_L`、`RearIndicator_R` |
| 制动灯 | `Stop_L`、`Stop_R`、`HighMountStop`、`TailCenterStop` |
| 倒车灯 | `Reverse_L`、`Reverse_R`、`ReverseCenter` |
| 雾灯 | `FrontFog_L`、`FrontFog_R`、`RearFog_L`、`RearFog_R`、`RearFogCenter` |
| 牌照照明 | `PlateIllumination_L`、`PlateIllumination_R`、`PlateCenter` |
| 迎宾照明 | `Courtesy_L`、`Courtesy_R` |
| 中央尾灯位置功能 | `TailCenterPosition` |
| 座舱与其他照明 | `CabinReading`、`Ambient`、`Cargo`、`InstrumentBacklight` |

### 5.1 派生灯光功能

`Hazard` 是由转向灯通道组成的派生功能，不是额外的灯具或发光面：

| 派生功能 | 组成通道 |
| --- | --- |
| `Hazard` | `FrontIndicator_L`、`FrontIndicator_R`、`SideIndicator_L`、`SideIndicator_R`、`RearIndicator_L`、`RearIndicator_R` |

某台车没有某个灯光功能时，不应为了满足词典而创建虚假的灯具或发光面。由 `Vehicle.json` 记录该车实际配置和模型绑定状态。

## 6. 标准交互操作 ID

`Vehicle.json` 的 `model.joints` 使用以下标准操作名称：

| 操作 ID | 含义 | 常见用途 |
| --- | --- | --- |
| `Open` | 开启 | 车门、前盖、尾门、充电口盖 |
| `Fold` | 折叠 | 外后视镜、遮阳板 |
| `Adjust` | 调节 | 后视镜、座椅靠背等 |
| `Slide` | 滑动 | 车窗、座椅 |
| `Steer` | 转向 | 方向盘 |
| `Wipe` | 扫掠 | 雨刮 |
| `Press` | 按压 | 踏板、拨杆、按钮 |
| `Articulate` | 多段或连杆式运动 | 多连杆或复合机构 |

操作名称描述交互，不描述零件的物理类别。具体运动类型、轴、枢轴、行程、角度范围和动画 Clip 由单车 `Vehicle.json` 与 USD 动画共同定义。

## 7. 原 Parts JSON 的迁移与退役规则

原 `vehicle.parts.v3.json` 的内容按以下方式吸收进本规范：

| 原字段 | 处理方式 |
| --- | --- |
| `slots` | 已迁移到第 2.2 节位置码与占位符。 |
| `partRules.id`、`partRules.zh` | 已迁移到第 3 节标准部件命名词典，并对部分英文术语作行业化修订。 |
| `partRules.nodeName` | 已并入文件名、Prim 名称和灯具子件命名规则。 |
| `partRules.parents` | 不迁移。它不是固定的实车父子树；每台车的实际 Prim 层级由该车 USD 决定。 |
| `partRules.presence` | 不迁移。部件存在状态是单车事实，由 `Vehicle.json` 记录。 |
| `partRules.motion` | 不迁移。运动行为由实际 USD 变换与 `Vehicle.json` 的关节绑定表达。 |
| `lightingChannelIds` | 已迁移到第 5 节。 |
| `derivedLighting` | 已迁移到第 5.1 节。 |
| `jointOperations` | 已迁移到第 6 节。 |
| `sourceNodePattern` | 已迁移到第 2.7 节。 |
| `version` | 不再单独维护 Parts 词典版本；本规范与 `Vehicle.json` 的 Schema 版本分别管理。 |

**退役条件：** 先更新所有车型的 `Vehicle.json` 键、USD Prim 命名及导入器验证逻辑，使其使用本规范的标准 Part ID；再更新 `vehicle.v3.schema.json` 中相关键约束和导入器；完成校验后，才删除独立的 `vehicle.parts.v3.json`。不要在同一项目中长期并行维护两份标准部件词典。

## 8. 吉利星愿参考资产清单

### 8.1 星愿现有文件名与节点名迁移建议

下表列出当前星愿清单中建议改为行业术语、统一分隔符或去除临时前缀的路径与节点名。它们是**目标命名建议**，不是声称磁盘上的文件已经改名。实际改名时必须同步更新引用、Prim 路径、动画 Clip ID 和 `Vehicle.json` 的 `model.file`、`model.parts`、`model.joints`、`model.lighting` 等相关路径。表中左右侧或四角示例的改名规则，应同步应用于对应的另一侧或角位。

| 现有文件路径或旧节点名 | 建议规范路径或节点名 | 命名理由 |
| --- | --- | --- |
| `Parts/BodyShell.usda` | `Parts/Body_Shell.usda` | Body Shell 是两个词，统一用下划线分隔 |
| `Parts/BodyShell_ExteriorDetail.usda` | `Parts/Body_Shell_Exterior_Detail.usda` | 明确车身外部细节组合 |
| `Parts/BodyShell_PaintSurfaces.usda` | `Parts/Body_Shell_Painted_Surfaces.usda` | 明确车身漆面集合 |
| `Parts/FrontPlate.usda` | `Parts/Front_License_Plate.usda` | 使用 License Plate 表达牌照部件 |
| `Parts/RearPlate.usda` | `Parts/Rear_License_Plate.usda` | 与前牌照保持一致 |
| `Parts/Hood_Skin.usda` | `Parts/Hood_Outer_Panel.usda` | 使用车身外板术语 |
| `Parts/HoodLatch.usda` | `Parts/Hood_Latch.usda` | 统一下划线分隔 |
| `Parts/HoodStrut_L.usda` | `Parts/Hood_Support_Strut_L.usda` | 明确为前盖支撑杆 |
| `Parts/HoodStrut_R.usda` | `Parts/Hood_Support_Strut_R.usda` | 明确为前盖支撑杆 |
| `Parts/Hatch.usda` | `Parts/Liftgate.usda` | 统一采用 Liftgate 表示带后窗的举升式尾门 |
| `Parts/Hatch_Skin.usda` | `Parts/Liftgate_Outer_Panel.usda` | 统一尾门术语和外板命名 |
| `Parts/Hatch_InnerTrim.usda` | `Parts/Liftgate_Trim_Panel.usda` | 统一尾门内饰板命名 |
| `Parts/HatchStrut_L_01.usda` | `Parts/Liftgate_Support_Strut_L_01.usda` | 明确为尾门支撑杆 |
| `Parts/Glass_Windshield.usda` | `Parts/Windshield.usda` | Windshield 已包含玻璃语义 |
| `Parts/Glass_Rear.usda` | `Parts/Rear_Window_Glass.usda` | 使用后窗玻璃通用术语 |
| `Parts/Door_FL_Skin.usda` | `Parts/Door_FL_Outer_Panel.usda` | 使用 Door Outer Panel 术语 |
| `Parts/Door_FL_InnerBody.usda` | `Parts/Door_FL_Inner_Panel.usda` | 区分内板与内饰板 |
| `Parts/Door_FL_InnerHandle.usda` | `Parts/Door_FL_Interior_Handle.usda` | 明确为车门内把手 |
| `Parts/Door_FL_OuterHandleAssembly.usda` | `Parts/Door_FL_Exterior_Handle_Assembly.usda` | 明确为车门外把手总成 |
| `Parts/FrontDoorGlass_SharedMesh.usda` | `Parts/Front_Door_Glass_SharedMesh.usda` | 共享几何名称统一分隔 |
| `Parts/RearDoorGlass_SharedMesh.usda` | `Parts/Rear_Door_Glass_SharedMesh.usda` | 共享几何名称统一分隔 |
| `Parts/Mirror_L.usda` | `Parts/Outside_Rearview_Mirror_L.usda` | 使用 Outside Rearview Mirror 术语 |
| `Parts/MirrorHead_L.usda` | `Parts/Outside_Mirror_Housing_L.usda` | 使用 Mirror Housing 术语 |
| `Parts/MirrorGlass_L.usda` | `Parts/Outside_Mirror_Glass_L.usda` | 明确为外后视镜镜片 |
| `Parts/ChargePortDoor.usda` | `Parts/Charge_Port_Door.usda` | 统一复合名称分隔 |
| `Parts/ChargePortHingeArm.usda` | `Parts/Charge_Port_Hinge_Arm.usda` | 统一复合名称分隔 |
| `Parts/ChargePortHingeBracket.usda` | `Parts/Charge_Port_Hinge_Bracket.usda` | 统一复合名称分隔 |
| `Parts/ChargePortHingePin.usda` | `Parts/Charge_Port_Hinge_Pin.usda` | 统一复合名称分隔 |
| `Parts/ChargePortLidMount.usda` | `Parts/Charge_Port_Lid_Mount.usda` | 统一复合名称分隔 |
| `Parts/FrontWiperArm_L.usda` | `Parts/Front_Wiper_Arm_L.usda` | 统一雨刮子件命名 |
| `Parts/FrontWiperBlade_L.usda` | `Parts/Front_Wiper_Blade_L.usda` | 统一雨刮子件命名 |
| `Parts/HeadLamp_L.usda` | `Parts/Headlamp_L.usda` | Headlamp 是行业常用单词拼法 |
| `Parts/FrontDayLamp_L.usda` | `Parts/Daytime_Running_Lamp_L.usda` | 使用 Daytime Running Lamp 术语 |
| `Parts/FrontTurnLamp_L.usda` | `Parts/Front_Turn_Signal_Lamp_L.usda` | 使用 Turn Signal Lamp 术语 |
| `Parts/SideTurnLamp_L.usda` | `Parts/Side_Turn_Signal_Lamp_L.usda` | 使用 Side Turn Signal Lamp 术语 |
| `Parts/TailInner_L.usda` | `Parts/Inner_Tail_Lamp_L.usda` | 区分尾门内侧尾灯 |
| `Parts/TailOuter_L.usda` | `Parts/Outer_Tail_Lamp_L.usda` | 区分车身外侧尾灯 |
| `Parts/HighStopLamp.usda` | `Parts/Center_High_Mounted_Stop_Lamp.usda` | 采用 CHMSL 全称 |
| `Parts/InteriorMirror.usda` | `Parts/Inside_Rearview_Mirror.usda` | 使用 Inside Rearview Mirror 术语 |
| `Parts/Dashboard.usda` | `Parts/Instrument_Panel.usda` | 使用 Instrument Panel 术语 |
| `Parts/Carpet.usda` | `Parts/Floor_Carpet.usda` | 明确为座舱地毯 |
| `Parts/SeatBack_R1L.usda` | `Parts/Seat_Backrest_R1L.usda` | 使用 Seat Backrest 术语 |
| `Parts/SeatBench_R2.usda` | `Parts/Bench_Seat_Assembly_R2.usda` | 明确为整排座椅总成 |
| `Parts/BenchBack_R2.usda` | `Parts/Bench_Seat_Backrest_R2.usda` | 统一长座椅子件名称 |
| `Parts/BenchCushion_R2.usda` | `Parts/Bench_Seat_Cushion_R2.usda` | 统一长座椅子件名称 |
| `Parts/Rim_FL.usda` | `Parts/Wheel_Rim_FL.usda` | 明确轮辋属于车轮 |
| `Parts/BrakeCarrier_FL.usda` | `Parts/Wheel_End_Frame_FL.usda` | 该节点是非旋转轮端参考框架，不是制动托架 |
| `Parts/Caliper_FL.usda` | `Parts/Brake_Caliper_FL.usda` | 使用完整制动卡钳名称 |
| `Parts/HubRotor_FL.usda` | `Parts/Wheel_Rotation_Frame_FL.usda` | 该节点是轮端旋转参考框架 |
| `Parts/BrakeDisc_FL.usda` | `Parts/Brake_Rotor_FL.usda` | Brake Rotor 是常用制动盘术语 |
| `Materials/BrakeDisc_Metal.usda` | `Materials/BrakeRotor_Metal.usda` | 与 Brake_Rotor 术语统一 |
| `Materials/Dashboard_Marking.usda` | `Materials/InstrumentPanel_Marking.usda` | 与 Instrument_Panel 术语统一 |
| `Materials/DashboardScreen_A.usda` | `Materials/InstrumentPanelScreen_A.usda` | 与 Instrument_Panel 术语统一 |
| `Materials/DashboardScreen_B.usda` | `Materials/InstrumentPanelScreen_B.usda` | 与 Instrument_Panel 术语统一 |
| `Textures/Dashboard_Marking_BaseColor_Emissive.png` | `Textures/InstrumentPanel_Marking_BaseColor_Emissive.png` | 与 Instrument_Panel 术语统一 |
| `Textures/DashboardScreen_BaseColor_Emissive.png` | `Textures/InstrumentPanelScreen_BaseColor_Emissive.png` | 与 Instrument_Panel 术语统一 |
| `Animations/FrontWiper_LWipe.usda` | `Animations/Front_Wiper_L_Wipe.usda` | 目标部件、位置和动作分段 |
| `Animations/FrontWiper_RWipe.usda` | `Animations/Front_Wiper_R_Wipe.usda` | 目标部件、位置和动作分段 |
| `Animations/Glass_FLLower.usda` | `Animations/Door_Glass_FL_Lower.usda` | 目标部件、位置和动作分段 |
| `Animations/Glass_FRLower.usda` | `Animations/Door_Glass_FR_Lower.usda` | 目标部件、位置和动作分段 |
| `Animations/Glass_RLLower.usda` | `Animations/Door_Glass_RL_Lower.usda` | 目标部件、位置和动作分段 |
| `Animations/Glass_RRLower.usda` | `Animations/Door_Glass_RR_Lower.usda` | 目标部件、位置和动作分段 |
| `Animations/HatchOpen.usda` | `Animations/Liftgate_Open.usda` | 与 Liftgate 标准名称统一 |
| `Animations/HatchClose.usda` | `Animations/Liftgate_Close.usda` | 与 Liftgate 标准名称统一 |
| `Animations/HoodOpen.usda` | `Animations/Hood_Open.usda` | 动作分隔符统一为下划线 |
| `Animations/HoodClose.usda` | `Animations/Hood_Close.usda` | 动作分隔符统一为下划线 |
| `Parts/Door_FL_Glass.usda` | `Parts/Door_Window_Glass_FL.usda` | 与标准 Part ID Door_Window_Glass_FL 对齐 |
| `Parts/Door_FR_Glass.usda` | `Parts/Door_Window_Glass_FR.usda` | 与标准 Part ID Door_Window_Glass_FR 对齐 |
| `Parts/Door_RL_Glass.usda` | `Parts/Door_Window_Glass_RL.usda` | 与标准 Part ID Door_Window_Glass_RL 对齐 |
| `Parts/Door_RR_Glass.usda` | `Parts/Door_Window_Glass_RR.usda` | 与标准 Part ID Door_Window_Glass_RR 对齐 |
| `Parts/FrontWiper_L.usda` | `Parts/Front_Wiper_L.usda` | 统一复合名称分隔 |
| `Parts/FrontWiper_R.usda` | `Parts/Front_Wiper_R.usda` | 统一复合名称分隔 |
| `Parts/FrontWiper_L_Spindle.usda` | `Parts/Front_Wiper_Spindle_L.usda` | 部件用途在前，位置码在末尾 |
| `Parts/FrontWiper_R_Spindle.usda` | `Parts/Front_Wiper_Spindle_R.usda` | 部件用途在前，位置码在末尾 |
| `Parts/FrontWiperArm_R.usda` | `Parts/Front_Wiper_Arm_R.usda` | 统一雨刮子件命名 |
| `Parts/FrontWiperBlade_R.usda` | `Parts/Front_Wiper_Blade_R.usda` | 统一雨刮子件命名 |
| `Parts/HeadLamp_R.usda` | `Parts/Headlamp_R.usda` | Headlamp 使用行业常用单词拼法 |
| `Parts/HeadLamp_L_Housing.usda` | `Parts/Headlamp_L_Housing.usda` | 与标准 Headlamp_L 对齐 |
| `Parts/HeadLamp_L_Lens.usda` | `Parts/Headlamp_L_Lens.usda` | 与标准 Headlamp_L 对齐 |
| `Parts/HeadLamp_L_Emitter.usda` | `Parts/Headlamp_L_Emitter.usda` | 与标准 Headlamp_L 对齐 |
| `Parts/FrontDayLamp_R.usda` | `Parts/Daytime_Running_Lamp_R.usda` | 与左侧日间行车灯命名一致 |
| `Parts/FrontTurnLamp_R.usda` | `Parts/Front_Turn_Signal_Lamp_R.usda` | 与左侧前转向灯命名一致 |
| `Parts/SideTurnLamp_R.usda` | `Parts/Side_Turn_Signal_Lamp_R.usda` | 与左侧侧转向灯命名一致 |
| `Parts/TailInner_R.usda` | `Parts/Inner_Tail_Lamp_R.usda` | 与左侧内尾灯命名一致 |
| `Parts/TailOuter_R.usda` | `Parts/Outer_Tail_Lamp_R.usda` | 与左侧外尾灯命名一致 |
| `Parts/Interior_FabricPanel.usda` | `Parts/Interior_Fabric_Panel.usda` | 统一复合名称分隔 |
| `Parts/RearInterior_Trim.usda` | `Parts/Rear_Interior_Trim.usda` | 统一复合名称分隔 |
| `Parts/SteeringColumn.usda` | `Parts/Steering_Column.usda` | 统一复合名称分隔 |
| `Parts/SteeringWheel.usda` | `Parts/Steering_Wheel.usda` | 统一复合名称分隔 |
| `Parts/WiperStalk.usda` | `Parts/Wiper_Switch_Stalk.usda` | 明确为雨刮控制拨杆 |
| `Parts/TurnSignalStalk.usda` | `Parts/Turn_Signal_Stalk.usda` | 统一复合名称分隔 |
| `Parts/PedalSet.usda` | `Parts/Pedal_Assembly.usda` | 使用 Pedal Assembly 术语 |
| `Parts/AcceleratorPedal.usda` | `Parts/Accelerator_Pedal.usda` | 统一复合名称分隔 |
| `Parts/BrakePedal.usda` | `Parts/Brake_Pedal.usda` | 统一复合名称分隔 |
| `Parts/SunVisor_L.usda` | `Parts/Sun_Visor_L.usda` | 统一复合名称分隔 |
| `Parts/SunVisor_R.usda` | `Parts/Sun_Visor_R.usda` | 统一复合名称分隔 |
| `Parts/SunVisor_L_VanityCover.usda` | `Parts/Sun_Visor_Vanity_Mirror_Cover_L.usda` | 明确化妆镜盖板用途 |
| `Parts/SunVisor_R_VanityCover.usda` | `Parts/Sun_Visor_Vanity_Mirror_Cover_R.usda` | 明确化妆镜盖板用途 |
| `Parts/SunVisorMount_L.usda` | `Parts/Sun_Visor_Mount_L.usda` | 统一复合名称分隔 |
| `Parts/SunVisorMount_R.usda` | `Parts/Sun_Visor_Mount_R.usda` | 统一复合名称分隔 |
| `Parts/SunVisorHingePost_L.usda` | `Parts/Sun_Visor_Hinge_Post_L.usda` | 统一复合名称分隔 |
| `Parts/SunVisorHingePost_R.usda` | `Parts/Sun_Visor_Hinge_Post_R.usda` | 统一复合名称分隔 |
| `Vehicle.json / Prim: X_ChargePortHingeBracket` | `Prim / Part ID: Aux_Charge_Port_Hinge_Bracket` | 项目重建的辅助铰链支架，去除含义不明的 X_ 前缀 |
| `Vehicle.json / Prim: X_ChargePortHingePin` | `Prim / Part ID: Aux_Charge_Port_Hinge_Pin` | 项目重建的辅助铰链销 |
| `Vehicle.json / Prim: X_ChargePortHingeArm` | `Prim / Part ID: Aux_Charge_Port_Hinge_Arm` | 项目重建的辅助铰链臂 |
| `Vehicle.json / Prim: X_ChargePortLidMount` | `Prim / Part ID: Aux_Charge_Port_Lid_Mount` | 项目重建的辅助盖板安装座 |
| `Vehicle.json / Prim: X_SunVisorMount_L` | `Prim / Part ID: Aux_Sun_Visor_Mount_L` | 项目重建的左遮阳板辅助安装件 |
| `Vehicle.json / Prim: X_SunVisorMount_R` | `Prim / Part ID: Aux_Sun_Visor_Mount_R` | 项目重建的右遮阳板辅助安装件 |
| `Vehicle.json / Prim: X_DoorHandleLinkage_FL` | `Prim / Part ID: Aux_Door_Handle_Linkage_FL` | 项目重建的左前门把手连接机构 |
| `Vehicle.json / Prim: X_DoorHandleLinkage_FR` | `Prim / Part ID: Aux_Door_Handle_Linkage_FR` | 项目重建的右前门把手连接机构 |
| `Vehicle.json / Prim: X_DoorHandleLinkage_RL` | `Prim / Part ID: Aux_Door_Handle_Linkage_RL` | 项目重建的左后门把手连接机构 |
| `Vehicle.json / Prim: X_DoorHandleLinkage_RR` | `Prim / Part ID: Aux_Door_Handle_Linkage_RR` | 项目重建的右后门把手连接机构 |
| `Vehicle.json / Prim: X_RearTurnEmitter_L` | `Prim / Part ID: Outer_Tail_Lamp_L_Turn_Signal_Emitter` | 按实际尾灯功能命名，不保留临时 X_ 前缀 |
| `Vehicle.json / Prim: X_RearTurnEmitter_R` | `Prim / Part ID: Outer_Tail_Lamp_R_Turn_Signal_Emitter` | 按实际尾灯功能命名，不保留临时 X_ 前缀 |
| `Vehicle.json / Prim: X_RearFogEmitter_R` | `Prim / Part ID: Inner_Tail_Lamp_R_Rear_Fog_Emitter` | 按实际后雾灯功能命名 |
| `Vehicle.json / Prim: X_ReverseEmitter_L` | `Prim / Part ID: Inner_Tail_Lamp_L_Reversing_Emitter` | 按实际倒车灯功能命名 |

以下清单保留星愿当前已整理资产的实际文件名，用作参考车型的资产盘点，不表示其他车型必须复制相同零件或采用相同 Prim 层级。新建资产按本规范的标准命名词典执行。现有文件如需改名，必须同时更新 USDA 引用、Prim 路径、动画目标和 `Vehicle.json` 绑定，不能只改磁盘文件名。

下面列出 1 个整车入口、184 个零件文件、63 个材质、15 张贴图和 10 段独立动画。正文文件路径均相对于 `USD/`；以 `/Vehicle` 开头的路径表示组合后 USD Stage 中的 Prim 路径。

### 整车入口

| 路径 | 对应内容 |
| --- | --- |
| `Vehicle.usda` | 整车打开入口。以 `/Vehicle` 为默认根，组装车身、轮组、制动组，并在 `/Vehicle/Animations` 下引入各个动作。 |

### 车身、前盖和尾门

| 路径 | 对应内容 |
| --- | --- |
| `Parts/BodyShell.usda` | 固定车身主体总成。装配前挡、固定灯具、雨刮、充电口和外覆盖件。 |
| `Parts/BodyShell_ExteriorDetail.usda` | 固定车身外饰的源组合网格，保留饰条、灯具周边及其他外观面组。 |
| `Parts/BodyShell_PaintSurfaces.usda` | 固定车身的外部漆面网格。门和前后盖各有自己的漆面网格。 |
| `Parts/Roof.usda` | 固定车顶的外部覆盖面。 |
| `Parts/FrontPlate.usda` | 车头牌照板及其显示表面。 |
| `Parts/RearPlate.usda` | 安装在固定车身上的后牌照板及其显示表面。 |
| `Parts/Hood.usda` | 前盖总成及其开合枢轴，装配前盖外板和锁扣。 |
| `Parts/Hood_Skin.usda` | 前盖漆面板，随前盖总成翻转。 |
| `Parts/HoodLatch.usda` | 安装在前盖总成中的锁扣几何。 |
| `Parts/HoodStrut_L.usda` | 左前盖撑杆实例，使用共用撑杆网格。 |
| `Parts/HoodStrut_R.usda` | 右前盖撑杆实例，使用共用撑杆网格。 |
| `Parts/HoodStrut_SharedMesh.usda` | 左右前盖撑杆共用的几何。各自的变换由左右零件文件保存。 |
| `Parts/Hatch.usda` | 尾门（Liftgate）总成及其开合枢轴，装配尾门外板、内饰、后窗玻璃、尾门侧灯和中置高位制动灯。 |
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
| `Parts/FrontDayLamp_L.usda` | 左侧日间行车灯总成（DRL），位于同侧前照灯内。 |
| `Parts/FrontDayLamp_L_Emitter.usda` | 左侧前日行灯独立发光面。 |
| `Parts/FrontTurnLamp_L.usda` | 左侧前转向信号灯总成，位于同侧前照灯内。 |
| `Parts/FrontTurnLamp_L_Emitter.usda` | 左侧前转向灯独立发光面。 |
| `Parts/SideTurnLamp_L.usda` | 左外后视镜上的侧转向信号灯总成，随镜壳运动。 |
| `Parts/SideTurnLamp_L_Emitter.usda` | 左外后视镜侧转向信号灯的独立发光面。 |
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
| `Parts/FrontDayLamp_R.usda` | 右侧日间行车灯总成（DRL），位于同侧前照灯内。 |
| `Parts/FrontDayLamp_R_Emitter.usda` | 右侧前日行灯独立发光面。 |
| `Parts/FrontTurnLamp_R.usda` | 右侧前转向信号灯总成，位于同侧前照灯内。 |
| `Parts/FrontTurnLamp_R_Emitter.usda` | 右侧前转向灯独立发光面。 |
| `Parts/SideTurnLamp_R.usda` | 右外后视镜上的侧转向信号灯总成，随镜壳运动。 |
| `Parts/SideTurnLamp_R_Emitter.usda` | 右外后视镜侧转向信号灯的独立发光面。 |
| `Parts/TailInner_R.usda` | 右侧尾门内尾灯总成，装在尾门上并随尾门开合。 |
| `Parts/TailInner_R_Housing.usda` | 右侧尾门内尾灯的灯壳和内部结构。 |
| `Parts/TailInner_R_Lens.usda` | 右侧尾门内尾灯的透镜或透明外罩。 |
| `Parts/TailInner_R_Emitter.usda` | 右侧尾门内尾灯的常规发光面，单独驱动的专用光区各有文件。 |
| `Parts/TailOuter_R.usda` | 右侧外尾灯总成，装在固定车身上。 |
| `Parts/TailOuter_R_Housing.usda` | 右侧外尾灯的灯壳和内部结构。 |
| `Parts/TailOuter_R_Lens.usda` | 右侧外尾灯的透镜或透明外罩。 |
| `Parts/TailOuter_R_Emitter.usda` | 右侧外尾灯的常规发光面，转向光区单独保存。 |
| `Parts/RearTurnEmitter_R.usda` | 右侧外尾灯上的独立后转向光区，随固定车身。 |
| `Parts/HighStopLamp.usda` | 中置高位制动灯（CHMSL）总成，位于后挡下沿并随尾门运动。 |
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
| `Parts/Dashboard.usda` | 仪表板（Instrument Panel）主体，包含显示屏、标记和面板的材质面组。 |
| `Parts/CenterConsole.usda` | 前排之间的中央控制台及该网格的表面细节。 |
| `Parts/InteriorMirror.usda` | 内后视镜（Inside Rearview Mirror）及其可调节镜面。 |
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
| `Parts/Rim_FL.usda` | 左前车轮轮辋，随对应车轮滚转。 |
| `Parts/BrakeCarrier_FL.usda` | 左前非旋转轮端参考节点，装配卡钳和制动盘旋转支路；这是模型运动框架，不代表实体制动托架。 |
| `Parts/Caliper_FL.usda` | 左前制动卡钳，跟随制动承载件的转向和悬架运动。 |
| `Parts/HubRotor_FL.usda` | 左前轮端旋转参考节点，与车轮轴心对齐。 |
| `Parts/BrakeDisc_FL.usda` | 左前制动盘（Brake Rotor）网格，跟随同角旋转参考节点滚转。 |
| `Parts/Wheel_FR.usda` | 右前轮滚转总成，组合轮胎和轮圈。 |
| `Parts/Tire_FR.usda` | 右前轮胎及该角安装位置，引用右侧轮胎共用网格。 |
| `Parts/Rim_FR.usda` | 右前车轮轮辋，随对应车轮滚转。 |
| `Parts/BrakeCarrier_FR.usda` | 右前非旋转轮端参考节点，装配卡钳和制动盘旋转支路；这是模型运动框架，不代表实体制动托架。 |
| `Parts/Caliper_FR.usda` | 右前制动卡钳，跟随制动承载件的转向和悬架运动。 |
| `Parts/HubRotor_FR.usda` | 右前轮端旋转参考节点，与车轮轴心对齐。 |
| `Parts/BrakeDisc_FR.usda` | 右前制动盘（Brake Rotor）网格，跟随同角旋转参考节点滚转。 |
| `Parts/Wheel_RL.usda` | 左后轮滚转总成，组合轮胎和轮圈。 |
| `Parts/Tire_RL.usda` | 左后轮胎及该角安装位置。 |
| `Parts/Rim_RL.usda` | 左后车轮轮辋，随对应车轮滚转。 |
| `Parts/BrakeCarrier_RL.usda` | 左后非旋转轮端参考节点，装配卡钳和制动盘旋转支路；这是模型运动框架，不代表实体制动托架。 |
| `Parts/Caliper_RL.usda` | 左后制动卡钳，跟随制动承载件的转向和悬架运动。 |
| `Parts/HubRotor_RL.usda` | 左后轮端旋转参考节点，与车轮轴心对齐。 |
| `Parts/BrakeDisc_RL.usda` | 左后制动盘（Brake Rotor）网格，跟随同角旋转参考节点滚转。 |
| `Parts/Wheel_RR.usda` | 右后轮滚转总成，组合轮胎和轮圈。 |
| `Parts/Tire_RR.usda` | 右后轮胎及该角安装位置，引用右侧轮胎共用网格。 |
| `Parts/Rim_RR.usda` | 右后车轮轮辋，随对应车轮滚转。 |
| `Parts/BrakeCarrier_RR.usda` | 右后非旋转轮端参考节点，装配卡钳和制动盘旋转支路；这是模型运动框架，不代表实体制动托架。 |
| `Parts/Caliper_RR.usda` | 右后制动卡钳，跟随制动承载件的转向和悬架运动。 |
| `Parts/HubRotor_RR.usda` | 右后轮端旋转参考节点，与车轮轴心对齐。 |
| `Parts/BrakeDisc_RR.usda` | 右后制动盘（Brake Rotor）网格，跟随同角旋转参考节点滚转。 |
| `Parts/Tire_R_SharedMesh.usda` | 右前胎和右后胎共用的轮胎网格。各角安装姿态在各自零件中保存。 |

### 材质

| 路径 | 对应内容 |
| --- | --- |
| `Materials/BodyPaint_Green.usda` | 绿色车漆，供固定车身、门皮、尾门及同色外把手等漆面复用，连接车漆遮蔽图。 |
| `Materials/BodyShell_Detail_07.usda` | 固定车身外饰组合网格的深色金属面组，07 是源材质编号。 |
| `Materials/BodyShell_Detail_Black.usda` | 固定车身外饰组合网格中的黑色细节面组。 |
| `Materials/BodyShell_Detail_DI.usda` | 固定车身的灰黑金属细节配方，DI 是保留的源面组标识。 |
| `Materials/BrakeDisc_Metal.usda` | 四角制动盘的金属外观。 |
| `Materials/Carpet.usda` | 座舱地毯及相关织物表面的外观，连接地毯底色贴图。 |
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


## 9. 行业术语参考

本规范选用的是项目内部统一的英文标准名称。汽车零部件名称在不同地区、OEM 和维修体系中可能存在同义词或地区差异，例如 `Hood/Bonnet`、`Liftgate/Tailgate`、`Rocker Panel/Side Sill`。本项目以本规范中的标准名称为准；遇到具体车型资料使用其他名称时，将其作为来源别名记录，不另建一套命名。

命名参考资料：

- [SAE J387 — Terminology: Motor Vehicle Lighting](https://www.elecenghub.com/NewSamples/SAE/133759963/SAE-J-387-2014-1.pdf#page=2)：灯具、前照灯、日间行车灯、倒车灯、转向灯和中置高位制动灯等术语。
- [SAE J2732 — General Seat Definitions](https://avadocuments2026.com/preview/sae-j2732-202007.pdf#page=5)：`Head Restraint`、`Seat Back`、`Seat Cushion` 等座椅术语。
- [MCG Automotive Glossary — Body Panels](https://automotive.mcgc.com/glossary_term/body-panels/)：`Hood`、`Fender`、`Quarter Panel`、`Rocker Panel`、`Tailgate` 等车身覆盖件术语。
- [I-CAR — Intro to Vehicle Parts Terminology](https://support.i-car.com/download/2387#page=17)：`Door Shell`、`Door Skin / Outer Door Panel`、车门铰链和内饰板等车门术语。
- [U.S. Department of Defense — Suspension System Components](https://media.defense.gov/2014/Jun/20/2002655912/-1/-1/1/140620-N-ZZ182-6554.pdf#page=9)：`Control Arm`、`Steering Knuckle`、`Shock Absorber`、`Stabilizer Bar` 等底盘术语。
- [Mayflower Consulting — Wheel-End Components](https://lightweighting.co/wp-content/uploads/2022/08/2022-Mayflower-Suspension-Caliper-Study-Preview.pdf#page=7)：轮端中的 `Lower Control Arm`、`Steering Knuckle`、`Brake Caliper`、`Brake Disc` 和 `Wheel Rim` 等术语。

上述资料用于确认常见行业叫法，不代表所有车型或供应商必须采用完全相同的零件拆分方式。具体拆分仍以实际模型、车型配置和可验证的结构信息为准。
