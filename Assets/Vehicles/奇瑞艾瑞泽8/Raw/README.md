# 奇瑞艾瑞泽8原始资料

来源为[奇瑞官方数字展厅](https://digital.chery.cn/vehicles/arrizo8/vr/index.html)，艾瑞泽 8，销售配置未核实。下载[模型容器](https://digital.chery.cn/vehicles/arrizo8/vr/fontre/project/id3/assets/model/model.ftrm)和[材质配置](https://digital.chery.cn/vehicles/arrizo8/vr/fontre/project/id3/assets/model.ftrn)。FTRM 内的 GLB 从 glTF 标记起按文件头长度取出。FTRN 的 JSON 从偏移 69 开始，以偏移 20 起的 20 字节循环异或解码。包内 `model.ftrn.decoded.json` 是已解码的材质配置，导入 GLB 后可直接按原网格名查找材质和外置贴图。

包内含原模型容器、车身、座舱、轮组、动画和车用贴图。展厅地面、背景和热点图标不随包提供。

Blender 若把 `off_lf_door` 设为活动动作，第 1 帧会显示开门。默认闭门用相应 `off_*_door` 动作末帧的变换。保留开合动作，清除对象上的自动播放或活动动作后再保存。

包内带灯具及部分点亮贴图。按现有材质槽恢复外观，灯光功能绑定要逐项比对，静态预览以关闭状态保存。

[下载留档](奇瑞艾瑞泽8.zip)
