# 大众高尔夫原始资料

来源为[墨西哥大众 Virtual Studio](https://www.vw.com.mx/app/virtual-studio/index.html)，版本 **2025 GTI**。在[官方发布清单](https://www.vw.com.mx/app/virtual-studio/release_data/release.json)中按场景 ID `xkq1lvy6` 定位配置，下载[外观](https://www.vw.com.mx/app/virtual-studio/release_data/asset/read/5tnr9lj2/VW_Golf_GTI_MY25_Ext.glb)、[座舱](https://www.vw.com.mx/app/virtual-studio/release_data/asset/read/u5a6blcq/VW_Golf_GTI_MY25_Int.glb)、[车轮](https://www.vw.com.mx/app/virtual-studio/release_data/asset/read/0t7vccrx/VW_Golf_GTI_MY25_Wheels_Jerez_19.glb)及这些部件引用的贴图。

保留三组原始模型、原有动画、车用贴图及场景配置。包内不含其他年款、备用轮组和展厅道具。资源 URL 和校验值见 ZIP 内 `原始资源来源.json`。

Blender 中一起导入 `模型/` 下的外观、座舱和车轮。用 `xkq1lvy6.scene.json` 的 `default_state` 选择默认材质和可见分组，再通过 `材质与贴图索引.json` 按资源 ID 找贴图。展厅专用玻璃折射在 Blender 中可用带色透明材质近似。

[下载留档](大众高尔夫.zip)
