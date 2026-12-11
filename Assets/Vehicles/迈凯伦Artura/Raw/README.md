# 迈凯伦Artura原始资料

来源为 HMX Media 公共 CDN 的 [Artura Coupé Flux Green USDZ](https://content.hmxmedia.com/A9Z28Y/u/Mclaren_p16_v622_Flux_68_green.usdz)。下载响应采用 gzip 时，解压后得到 USDZ 文件。

包内是包含 42 张贴图的原始 USDZ。源文件的部分材质绑定缺少 `MaterialBindingAPI` 声明，Blender 导入时会报兼容性警告。具体销售年款和使用授权未知。

解开车型 ZIP 后，直接按 USD 导入内层 USDZ，并开启材质导入与贴图打包。若出现材质绑定警告，按源 USD 的 `material:binding` 逐项核对相关网格和贴图。保留原始 USDZ，修正只在导入副本中进行。

[下载留档](迈凯伦Artura.zip)
