# 奇瑞瑞虎9原始资料

来源为[奇瑞官方数字展厅](https://digital.chery.cn/vehicles/tiggo9/vr/index.html)，瑞虎 9 展厅五座／七座共用模型。下载[模型容器](https://digital.chery.cn/vehicles/tiggo9/vr/fontre/project/id3/assets/model/model.ftrm)和[材质配置](https://digital.chery.cn/vehicles/tiggo9/vr/fontre/project/id3/assets/model.ftrn)。FTRM 内的 GLB 从 glTF 标记起按文件头长度取出。FTRN 的 JSON 从偏移 69 开始，以偏移 20 起的 20 字节循环异或解码。包内 `model.ftrn.decoded.json` 是已解码的材质配置，导入 GLB 后可直接按原网格名查找材质和外置贴图。

包内含原模型容器、动画、车用贴图和源模型自带的座椅与轮辋变体。展厅地面、背景和热点图标不随包提供。

Blender 若把 `off_lf_door` 设为活动动作，第 1 帧会显示开门。默认闭门用相应 `off_*_door` 动作末帧的变换。保留开合动作，清除对象上的自动播放或活动动作后再保存。

[下载留档](奇瑞瑞虎9.zip)
