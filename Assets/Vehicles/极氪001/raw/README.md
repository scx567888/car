# 极氪001原始资料

来源为视车科技托管的[极氪 001 展厅案例](https://www.auto00.com/ZEEKR.html)，选用网页 22 英寸轮组。由[展厅脚本](https://www.auto00.com/jike-demo/Cyberide.js)定位车身、轮胎、轮圈和制动件，按包内清单下载 `static/` 原始 glTF、BIN 和贴图。

`ShowroomSettings/` 中的六份材质配置来自展厅脚本的 `productData`，按清单中的 `productGltf` 路径定位。恢复外观时，将各配置的 `materials` 应用到对应 glTF 的同名材质，并保留 glTF 原有的贴图绑定。轮组按车身的四角定位点装配，左右轮面均朝向车外。包内不含展厅背景和其他轮组。具体销售配置未知。

Blender 中先导入 `static/body.gltf`。轮胎、轮圈、卡钳和前后制动盘从独立 glTF 装配。解压时保留 `static/` 的相对路径，以便 glTF 找到相邻 BIN 和贴图。

[下载留档](极氪001.zip)
