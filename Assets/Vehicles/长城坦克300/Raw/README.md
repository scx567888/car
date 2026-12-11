# 长城坦克300原始资料

来源为[坦克 300 越野版 720 展厅存档](https://web.archive.org/web/20240914142113/https://www.tanksuv.com/tank300-720.html)，模型和配置仍在[长城官网资源服务器](https://res.gwm.com.cn/tank/tanksite/720/fontre/project/tank/assets/model/model.ftrm)。依包内 `SourceManifest.json` 下载 FTRM、FTRN 和所选车型贴图，FTRM 从 glTF 标记起按头部长度提取。FTRN 从偏移 69 开始，以偏移 20 起的 20 字节循环异或解码。包内 `Extracted/model.json` 可直接用于查找网格材质和贴图。

包内含原模型容器、材质配置和越野版所用车用贴图。展厅地面和背景贴图不随包提供。

Blender 若把 `off_door` 设为活动动作，第 1 帧会显示开门。按其末帧设置四门的静置变换，保留动作，清除对象上的自动播放或活动动作后再保存。

[下载留档](长城坦克300.zip)
