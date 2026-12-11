# 大众ID.4原始资料

来源为[墨西哥大众 Virtual Studio](https://www.vw.com.mx/app/virtual-studio/index.html)，版本 **2025 Pro S**。在[官方发布清单](https://www.vw.com.mx/app/virtual-studio/release_data/release.json)中按场景 ID `8wtekuqa` 定位配置，下载[外观](https://www.vw.com.mx/app/virtual-studio/release_data/asset/read/dho9332n/VW_ID4_PRO-S_MY25_Exterior.glb)、[座舱](https://www.vw.com.mx/app/virtual-studio/release_data/asset/read/pu1kk53z/VW_ID4_PRO-S_MY25_Interior.glb)、[车轮](https://www.vw.com.mx/app/virtual-studio/release_data/asset/read/zxvnmjfs/VW_ID4_PRO-S_MY25_Wheels_Ystad_20.glb)及这些部件引用的贴图。

清单标记为传输封装的 GLB，包内为展厅加载器解封后交给 glTF 解析器的模型字节。

保留三组原始模型、原有动画、车用贴图及场景配置。包内不含其他年款、备用轮组、展厅道具和草地贴图。资源 URL 和校验值见 ZIP 内 `原始资源来源.json`。

Blender 中一起导入 `模型/` 下的外观、座舱和车轮。用 `8wtekuqa.scene.json` 的 `default_state` 选择默认材质和可见分组，再通过 `材质与贴图索引.json` 按资源 ID 找贴图。展厅专用玻璃折射在 Blender 中可用带色透明材质近似。

[下载留档](大众ID.4.zip)
