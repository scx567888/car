# 奇瑞瑞虎9原始资料

来源为[奇瑞官方数字展厅](https://digital.chery.cn/vehicles/tiggo9/vr/index.html)，瑞虎 9 展厅五座／七座共用模型。下载[模型容器](https://digital.chery.cn/vehicles/tiggo9/vr/fontre/project/id3/assets/model/model.ftrm)和[材质配置](https://digital.chery.cn/vehicles/tiggo9/vr/fontre/project/id3/assets/model.ftrn)。FTRM 内的 GLB 从 glTF 标记起按文件头长度取出。FTRN 的 JSON 从偏移 69 开始，以偏移 20 起的 20 字节循环异或解码。贴图地址按配置和包内清单取得。

包内含原模型容器、动画、车用贴图和源模型自带的座椅与轮辋变体。展厅地面、背景和热点图标不随包提供。

生成 Blender 静态检查文件时，默认门姿态取关闭动作 `off_lf_door` 的最后一帧。将该姿态设为静置变换，保留原动作，关闭自动播放。

[下载留档](奇瑞瑞虎9.zip)
