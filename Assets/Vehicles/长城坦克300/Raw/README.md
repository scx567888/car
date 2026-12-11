# 长城坦克300原始资料

来源为[坦克 300 越野版 720 展厅存档](https://web.archive.org/web/20240914142113/https://www.tanksuv.com/tank300-720.html)，模型和配置仍在[长城官网资源服务器](https://res.gwm.com.cn/tank/tanksite/720/fontre/project/tank/assets/model/model.ftrm)。依包内 `SourceManifest.json` 下载 FTRM、FTRN 和所选车型贴图，FTRM 从 glTF 标记起按头部长度提取。FTRN 从偏移 69 开始，以偏移 20 起的 20 字节循环异或解码。

54 个源件已重下校验。原展厅入口已改版，旧贴图条目有 404，所选车辆材质未引用这些旧条目。

已精简展厅地面和场景背景贴图。

[下载留档](长城坦克300.zip)
