# 本田思域原始资料

来源为[东风本田官方 3D 展厅](https://www.dongfeng-honda.com/3d/civic-eHEV/)，第十一代思域 e:HEV。下载[模型容器](https://www.dongfeng-honda.com/3d/civic-eHEV/fontre/project/id3/assets/model/model.ftrm)和[材质配置](https://www.dongfeng-honda.com/3d/civic-eHEV/fontre/project/id3/assets/model.ftrn)。FTRM 内的 GLB 从 glTF 标记起按文件头长度取出，对应 `model-extracted.glb`。FTRN 的 JSON 从偏移 69 开始，以偏移 20 起的 20 字节循环异或解码。贴图地址按配置和包内清单取得。

保留原模型、动画、车用贴图与环境反射 HDR；中控贴图和 HDR 本次补齐。 展厅背景及热点图标按需精简。已重新下载并核对保留的源件。

[下载留档](本田思域.zip)
