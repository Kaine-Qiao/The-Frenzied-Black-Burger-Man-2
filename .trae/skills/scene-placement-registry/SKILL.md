---
name: scene-placement-registry
description: Record and use exact Unity object positions and bounds when placing scene content. Use when adding, moving, scaling, or arranging objects, or says 放东西、摆场景、记录坐标、避免穿模. Do not use for assets outside scenes.
---

# Scene Placement Registry

往场景放入、移动或缩放物品时，必须登记实际 Transform 和包围盒，后续摆放先读取登记，避免猜坐标。

## 登记位置

```text
.trae/skills/scene-placement-registry/references/scene-layout.md
```

## 必记字段

每个独立物品记录：

- 场景名与完整层级路径
- 物品名称和用途
- 世界坐标 Position `(x,y,z)`
- 世界旋转 Euler `(x,y,z)`
- 本地/世界 Scale
- 世界包围盒中心 Center、尺寸 Size、最小点 Min、最大点 Max
- 父物体坐标系；离屏舞台要注明舞台偏移
- 可站立面、座位面、屏幕面等交互面的高度和朝向
- 数据来源：实测 / 代码计算 / 估计

## 执行规则

1. 放入前先查同一场景已有登记，确认目标区域没有被墙体、家具、相机或交互物占用。
2. 优先通过 Unity Renderer.bounds 或 Collider.bounds 实测，不把 Transform.localScale 当成真实长宽高。
3. 代码生成场景时，将关键物品的上述数据写入 `Library/placement.log`，并同步更新登记表。
4. 移动、缩放、删除物品后立即更新或删除对应登记，不保留过期坐标。
5. 后续新增物品根据包围盒间距、地面高度、角色通行宽度和相机视线摆放。
6. 无法实测时标为“估计”，运行后必须校正，不能声称位置已确认。
7. 人物、相机、电视屏幕、床、沙发、门、交互点属于关键物品，必须登记。

## 防错检查

- Min.y 是否贴地或贴合支撑面
- 是否穿墙、穿家具、悬空、遮挡屏幕
- 门和走廊是否保留通行空间
- 相机近裁剪面是否穿过模型
- 子物体是否因父级旋转、缩放产生意外偏移
