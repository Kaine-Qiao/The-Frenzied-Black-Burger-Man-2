---
name: project-organization
description: Enforce consistent file folders and Unity scene hierarchy for every new asset or object. Use when creating, importing, moving, or renaming files and scene objects, or says 整理文件、统一格式、分类摆放. Do not use for gameplay logic changes.
---

# Project Organization

所有文件和场景对象必须按统一规则归类，禁止散放在根目录、随意命名或重复建同类目录。

## Assets 文件目录

```text
Assets/
├── Scenes/                 场景文件
├── Scripts/
│   ├── Gameplay/           玩家、交互、战斗等运行时逻辑
│   ├── Cinematic/          过场、镜头、字幕、新闻播放
│   ├── UI/                 界面
│   └── Systems/            存档、音频、游戏状态等系统
├── Editor/                 仅编辑器构建、审计工具
├── Models/
│   ├── Characters/         游戏直接使用的角色模型
│   ├── Home/               房屋与室内模型
│   └── Props/              道具模型
├── 素材文件夹/             下载或用户提供的原始素材，按内容分类
├── Animations/             动画片段与 AnimatorController
├── Materials/              材质，按功能继续分目录
├── Textures/               通用贴图；模型专属贴图随模型保存
├── RenderTextures/         RenderTexture
├── Audio/                  音乐、音效、配音
├── Prefabs/                预制体
└── Resources/              仅运行时必须按路径加载的资源，谨慎使用
```

Blender 源工程与生成脚本放项目根目录 `Blender/`；诊断日志放 `Library/`，不要放进 Assets。Skill 放 `.trae/skills/`。

## 场景层级

```text
Scene
├── 00_系统/                游戏管理、音频、全局系统
├── 01_主角/                主角及其相机、交互点
├── 02_房屋环境/            房屋、墙体、地板、室外
├── 03_家具/                家具与静态道具
├── 04_交互物/              门、沙发、可拾取物
├── 05_灯光/                灯光
├── 06_相机/                非玩家相机
└── 90_过场/                过场总根节点
    ├── 新闻演播室/
    ├── 受害者住宅/
    ├── 公寓门口/
    └── 相机机位/
```

离屏舞台必须统一归在过场根节点下，禁止散落世界原点。子物体使用能表达用途的名称，禁止长期保留 `Cube`、`GameObject`、`New Text` 等默认名。

## 命名与移动规则

- 脚本使用 PascalCase，材质 `M_名称`，RenderTexture `RT_名称`，AnimatorController 与角色同名。
- 同一物品只保留一个权威位置；移动文件时连同 `.meta` 一起移动，并更新所有路径引用。
- 新功能替换旧功能后，删除旧菜单、废弃脚本、重复目录和无引用资源。
- 不为了整齐而随意移动 Unity 插件、Packages、用户原始资产或仍被引用的文件。
- 每次新增文件或场景对象后检查其最终路径；不符合规范立即归档，不堆积到以后。
