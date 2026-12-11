# 吉利星愿原始资料

来源为[吉利全球 3D 展厅](https://global.geely.com/digital/3d/en/ex2)，EX2 左舵绿色外观、黑色座舱。使用[资源配置](https://global.geely.com/digital/3d/config.json)和[场景](https://global.geely.com/digital/3d/2149545.json)中的 E22H 分支。文件地址与校验值见 ZIP 内的获取清单。

包内含整车主模型 `E22H.glb`、尾门附件与字标、座舱辅件、四段动作、车用贴图和内外饰材质配置。`E22H_G_2026.glb` 提供前舱盖撑杆。

左舵装配启用 `E22H_Differential parts_L`，关闭 `E22H_Differential parts_R`。子节点随父组关闭，即使子节点自身标记为启用。

尾门尾灯网格 `E22H_houdeng` 有两个三角面引用未定义的材质 `256913575`。包内获取清单记录同一网格、同一槽位在展厅原始模板中的材质 `291874822`。该材质无需表面贴图。包内含其余灯组材质使用的透明度贴图、法线贴图和共享反射贴图 `HDR01`。

[下载留档](吉利星愿.zip)
