# 本田雅阁原始资料

来源为[新加坡本田第十代雅阁展厅存档](https://web.archive.org/web/20191119174653/https://www.honda.com.sg/new-cars/sedan/accord/caritem/carmodelitem/10.html)，2019 年右舵 Lunar Silver Metallic。原件来自[展厅域名](https://honda.3dconfiguration.com/)。先取 `config.json` 和 `879040.json`，按场景实例的 asset ID 下载车用 PlayCanvas JSON 和贴图。

包内含 14 个车体模型、场景配置、车用贴图和车漆使用的 `Blur_soft` 反射立方贴图六面。反射图按 `config.json` 中资产 `28310850` 的六个贴图引用取得，文件地址与校验值见包内获取清单。展厅背景模型与投影模型不随包提供。

外车漆 `LunarSilverMetallic` 用 `sf_noise_grain_01.png` 的红通道作为金属度贴图，使用第一套 UV 及 4 × 4 平铺。门框内侧的 `LunarSilverMetallicIn` 平铺为 2 × 2。两个材质均使用 `Blur_soft`，AO 使用第二套 UV。Blender 预览可将六面转换成等距柱状环境贴图。保留平铺比例，颗粒反差可围绕贴图红通道均值 0.779 收到原幅度的 23%。

按 PlayCanvas 材质配置还原贴图的 UV 通道、平铺倍率和偏移。`useMetalness` 控制是否应用 `metalness`。

PlayCanvas JSON 自带逐顶点法线。转 Blender 时，先按原索引建三角面并启用平滑着色，再按面角写入对应顶点的源法线。平滑后应检查面角法线与源数据一致。

按 `879040.json` 的物体层级变换装配右舵车型。模型 JSON 的 `meshInstances` 通过 `config.json` 中对应模型资产的 `data.mapping` 查材质。导出预览前用实体模式检查法线，再切到渲染模式检查车漆。

[下载留档](本田雅阁.zip)
