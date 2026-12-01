---
name: aesthetic-feedback-loop
description: Learn the user's visual preferences through iterative feedback. Use when creating or revising models, scenes, lighting, UI, animation, or when the user says 不好看、风格不对、调整审美、再改一下. Do not use for purely technical bugs.
---

# Aesthetic Feedback Loop

把每次审美反馈转化为可复用规则，再基于规则产出，形成持续迭代。

## 核心循环

1. 读取 `.trae/skills/aesthetic-feedback-loop/references/aesthetic-memory.md`。
2. 产出前检查已有规则，优先匹配用户现有资产，不凭空更换风格。
3. 用预览图、对比图或实际运行结果验证，不只凭代码判断。
4. 用户指出问题后，先区分事实、偏好和猜测，必要时只问一个关键问题。
5. 只修改用户指出的维度，保留已获认可的部分。
6. 修改后再次验证，并向用户展示结果。
7. 将本次反馈整理成规则，追加到审美经验文件，再进入下一轮。

## 反馈转化格式

每次有效反馈记录：

```markdown
## YYYY-MM-DD 主题
- 用户反馈：原话或忠实概括
- 问题定位：具体哪里不符合预期
- 修改结果：实际改了什么
- 长期规则：以后产出必须遵守的可执行约束
- 适用范围：角色 / 场景 / 灯光 / UI / 动画 / 全局
- 置信度：明确偏好 / 单次偏好 / 待验证
```

不要把“用户没说话”当成认可。单次反馈只记为单次偏好，重复出现后再升级为稳定规则。

## 产出约束

- 先服从用户明确提供的参考模型、截图和现有项目画风。
- 修改颜色、比例、纹理等参数时，保留修改前版本或可重跑脚本。
- 不擅自增加用户未要求的装饰、五官、特效或风格元素。
- 连续两次修改仍不符合预期时，停止盲目尝试，给出少量明确选项让用户确认方向。
- 经验文件记录规则，不记录大段对话和无关技术细节。
