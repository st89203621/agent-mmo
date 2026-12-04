古风仙子模型源文件放置目录

菜单：Lunhui/Configure Guofeng Model（按以下优先级自动选择管线）
1. guofeng_model.fbx   —— 已带人形骨骼的模型（如 Meshy/Mixamo 导出带骨骼 FBX）：
   自动配置 Humanoid 导入，直接挂项目动画控制器，蒙皮质量最佳。
2. guofeng_model.obj   —— 静态网格（无骨骼，如 Meshy 导出的 OBJ）：
   自动蒙皮到项目人形骨骼（最近骨骼加权），获得走路/攻击/技能/翻滚动画，
   保留模型自身外观；配 guofeng_model.mtl 与 guofeng_tex.png 使用。
3. 两者都没有 —— 用项目自带女性角色美术构建古风仙子（保底可用）。

生成结果：Resources/Art/GuofengModel/guofeng_model.prefab
校验菜单：Lunhui/Verify Guofeng Model（实际驱动动画验证）。

