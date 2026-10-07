# Unity 多角色持枪系统重构：Humanoid 动画、双手 IK 与瞄准系统的协同

给《海岸行动》接入不同角色后，持枪出了几个问题：射击动作里的后坐不明显，向上看时枪口跟不上，左手有时也会离开握把。

先查的是后坐。动画本身有动作，但右手 IK 一直把手腕拉回固定的持枪位置，刚播出来的位移又被覆盖了。降低右手权重能留住后坐，不过接着发现，枪的瞄准也变弱了。

原因出在处理顺序：原来先瞄准，再把结果和动画混合。右手权重降低，瞄准的影响也一起被压低。后来改成先混合动画与校准姿态，再单独施加瞄准旋转。

下面是关键顺序，省略了角度限制、平滑和臂长处理：

```csharp
Vector3 solvedRight = Vector3.Lerp(
    rightPosition, targetRightPosition, RightHandIKWeight);
Quaternion solvedRotation = Quaternion.Slerp(
    animatedRightRotation, targetRightRotation, RightHandIKWeight);

Quaternion aim = Quaternion.FromToRotation(
    transform.forward, (combat.WeaponAimTarget - solvedRight).normalized);
solvedRight = chest.position + aim * (solvedRight - chest.position);
solvedRotation = aim * solvedRotation;
```

这里的 RightHandIKWeight 用来混合姿态。目标算好之后，再交给满权重的 IK 求解。目标里已经保留了动画动作，所以不会像之前那样直接拉回固定站姿。

左手脱握也和这个顺序有关。右手和枪已经转过去，左手却还在追变换前的握把位置。修正时用最终右腕的位置和旋转重新计算左手目标，让两只手跟着同一套枪械姿态走，也不再在 IK 完成后单独旋转枪。

最后检查的不只是站立持枪，还包括蹲下、跳跃、换弹和上下观察。换角色时保留各自的骨骼校准，混合、瞄准和双手跟随这套逻辑继续共用。
