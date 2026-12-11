# 长城H6原始资料

来源为[长城汽车数字展厅](https://havalvr.gwm.com.cn/newh6/index.html)，新一代哈弗 H6。使用[资源配置](https://havalvr.gwm.com.cn/newh6/20240819/webgl/config.json)和[场景](https://havalvr.gwm.com.cn/newh6/20240819/webgl/2021085.json)，按包内清单下载车身、独立尾门、`Take 001.glb` 动作及车用贴图。

扬声器 AO 贴图采用官网 Basis 格式。Blender 读原 GLB 的中文 JSON 时会报 UTF-8 错误。将副本的 JSON chunk 用 ASCII 转义重写、按 4 字节对齐并更新 GLB 长度，保留 BIN chunk，可导入车身、尾门及动作。

`2021085.json` 中 `TURNK` 是与 `H6` 车身同级的分支。按 `TURNK → Trunk_all → Trunk` 的场景层级组装 `Trunk_01`、`Trunk_Glass0` 和 `Trunk_Glass`，并按场景配置绑定各自材质。

前门按键附近的小面及前、后门文字网格使用展厅原始模板中同槽位的材质。对应关系见包内获取清单的 `materialBindings`，这三种材质均无需表面贴图。

车身模型为 `原始主模型.glb`，尾门模型为 `TURNK.glb`。Basis 贴图先用 `basisu -unpack -file <文件.basis> -no_ktx` 解码为 PNG，优先取 RGBA32 输出并保留所需通道。法线、AO 和遮罩在 Blender 中按 Non-Color 载入。

[下载留档](长城H6.zip)
