# 本田雅阁原始资料

来源为[新加坡本田第十代雅阁展厅存档](https://web.archive.org/web/20191119174653/https://www.honda.com.sg/new-cars/sedan/accord/caritem/carmodelitem/10.html)，2019 年右舵 Lunar Silver Metallic。原件来自[展厅域名](https://honda.3dconfiguration.com/)。先取 `config.json` 和 `879040.json`，按场景实例的 asset ID 下载车用 PlayCanvas JSON 和贴图。

包内含 14 个车体模型、场景配置和车用贴图。环境和投影模型不随包提供。

按 PlayCanvas 材质配置还原贴图的 UV 通道、平铺倍率和偏移。`useMetalness` 控制是否应用 `metalness`。

PlayCanvas JSON 自带逐顶点法线。转 Blender 时，先按原索引建三角面并启用平滑着色，再按面角写入对应顶点的源法线。平滑后应检查面角法线与源数据一致。

[下载留档](本田雅阁.zip)
