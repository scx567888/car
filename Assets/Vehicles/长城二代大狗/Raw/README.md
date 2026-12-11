# 长城二代大狗原始资料

来源为[哈弗二代大狗 PHEV 展厅存档](https://web.archive.org/web/20240312015105/https://havalvr.gwm.com.cn/hdogphev/index.html)。包内源件来自展厅 `20230922` 版，包括[模型](https://web.archive.org/web/20240312015128id_/https://havalvr.gwm.com.cn/hdogphev/20230922/dygl/hdogphev/model/models/H-dog-PHEV.dyb)、[材质配置](https://web.archive.org/web/20240312015128id_/https://havalvr.gwm.com.cn/hdogphev/20230922/dygl/hdogphev/model/dygl.cfg)、车用贴图、交互配置和灯光配置。各文件的存档地址见包内获取清单。

从 DYB 的 glTF 标记起，按 GLB 文件头中的长度提取整车模型。包内含灯光遮罩和部分车用反射贴图。完整外观缺少轮胎颜色 `tire_map_color.jpg`、轮胎法线 `tire_map_c.jpg`、灯壳 `11_headlight_plastic.jpg`、点亮图集 `car_map_open.jpg` 和部分反射贴图。

导入 Blender 后按 `dygl.cfg` 的原网格名绑定材质和贴图。检查车本体时隐藏展厅地面及背景，光照和点亮效果以包内现存贴图为限。

[下载留档](长城二代大狗.zip)
