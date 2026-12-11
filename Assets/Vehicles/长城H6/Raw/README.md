# 长城H6原始资料

来源为[长城汽车数字展厅](https://havalvr.gwm.com.cn/newh6/index.html)，新一代哈弗 H6。使用[资源配置](https://havalvr.gwm.com.cn/newh6/20240819/webgl/config.json)和[场景](https://havalvr.gwm.com.cn/newh6/20240819/webgl/2021085.json)，按包内清单下载车身、独立尾门、`Take 001.glb` 动作及车用贴图。

26 个源件已重下校验。扬声器 AO 的 WebP 缺失，包内有官网 Basis 版本。Blender 读原 GLB 的中文 JSON 时会报 UTF-8 错误。将副本的 JSON chunk 用 ASCII 转义重写、按 4 字节对齐并更新 GLB 长度，保留 BIN chunk，可导入车身、尾门及动作。

展厅场景引用了源配置未登记的三个材质 ID（185865849、185865853、191245120），对应网格已保留。

[下载留档](长城H6.zip)
