# 吉利星瑞原始资料

来源为[吉利中国车型页存档](https://web.archive.org/web/20230130215452/https://preface.geely.com/preface)链接的[吉利线上展厅](https://web.archive.org/web/20230515182944/https://hall.geely.com/)，选择星瑞 `car_code=xr`。包内 `XingRui_SourceManifest.json` 记录原件的获取地址，资源来自Gempoll 托管的公开副本。[Gempoll 资源目录](https://demo.gempoll.com/Geely/test/playcanvas/1.4.4/)

包内含车身、内饰、四门、尾门、轮组和天窗，以及车用贴图、动画和展厅配置。车用贴图采用默认格式。具体销售配置未知。

贴图按各材质指定的 UV 通道、平铺倍率和偏移应用。座椅与车顶内衬的法线贴图需要按源配置重复平铺，带遮罩的材质以透明度参数乘以遮罩通道。

`XingRui_EXT.glb` 的 `EXT_28` 有一块简化的车底封板，与灯具等部件共用高光材质 `Flight_02_WE`（金属度 1、光泽度 100）。做 Blender 底部检查时，可仅给这块封板单独指定哑光材质。

天窗玻璃与边框使用包内的 `New Cubemap.dds` 和 `White.jpg`。天窗下方的 `Sunproof_03` 引用材质 `96914363`，源配置缺少该定义，无法确定这块网格是否使用独立贴图。[吉利展厅原始配置存档](https://web.archive.org/web/20240513020545id_/https://hall.geely.com/playcanvas/1.4.4/config.json)

整车用 `1406511.json` 的 `XingRui` 分支装配，材质参数读 `config02.json`。从外观和座舱确认四门位置、座椅纹理和天窗材质。

[下载留档](吉利星瑞.zip)
