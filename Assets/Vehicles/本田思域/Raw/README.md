# 本田思域原始资料

来源为[东风本田官方 3D 展厅](https://www.dongfeng-honda.com/3d/civic-eHEV/)，第十一代思域 e:HEV。下载[模型容器](https://www.dongfeng-honda.com/3d/civic-eHEV/fontre/project/id3/assets/model/model.ftrm)和[材质配置](https://www.dongfeng-honda.com/3d/civic-eHEV/fontre/project/id3/assets/model.ftrn)。FTRM 内的 GLB 从 glTF 标记起按文件头长度取出。FTRN 的 JSON 从偏移 69 开始，以偏移 20 起的 20 字节循环异或解码。贴图地址按配置和包内清单取得。

包内含原模型容器、动画、车用贴图和环境反射 HDR。展厅背景和热点图标不随包提供。

生成 Blender 静态检查文件时，默认门姿态取关闭动作 `off_lf_door` 的最后一帧。将该姿态设为静置变换，保留原动作，关闭自动播放。

[下载留档](本田思域.zip)
