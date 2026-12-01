---
name: free-asset-hunter
description: Search, download, and organize free 3D assets for this Unity project. Use when the user asks for models, materials, HDRIs, animations, or says 找素材、下载模型、要素材. Do not use for paid assets or editing existing code.
---

# Free Asset Hunter

为当前项目自动寻找、下载并整理免费 3D 素材。

## 授权约定

用户已明确授权：下载素材无需逐项询问同意，可直接执行下载命令。若工具弹出权限确认，执行命令后等待最多 40 秒让用户手动同意，再继续。不要因此停止整个任务。

## 保存位置

所有成品放入：

```text
Assets/素材文件夹/<类别或素材名>/
```

建议结构：

```text
Assets/素材文件夹/卧室家具/
Assets/素材文件夹/走廊门/
Assets/素材文件夹/物证立牌/
Assets/素材文件夹/角色/
Assets/素材文件夹/动画/
```

保留原始 `.meta`、贴图、许可说明和来源信息。优先 FBX，其次 OBJ/GLB；需要时可用 Blender 转换。

## 搜索顺序

1. Quaternius — quaternius.com，低模，CC0，优先
2. Kenney — kenney.nl/assets，风格化资产包，CC0
3. Poly Haven — polyhaven.com，材质、HDRI、模型，CC0
4. ambientCG — ambientcg.com，材质，CC0
5. Poly Pizza — poly.pizza，低模，检查 CC0/CC-BY
6. Mixamo — mixamo.com，角色动画，免费账号
7. Sketchfab — sketchfab.com，仅 Downloadable 且许可允许
8. OpenGameArt — opengameart.org，按许可筛选
9. 国内备选 — 爱给网 aigei.com、CG模型网 cgmodel.com、3D66 3d66.com

若首选网站没有合适素材，换下一个；仍没有就使用网页搜索扩大关键词、同义词、风格词和格式词，直到找到可用候选。不要把搜索页当素材下载。

## 选择标准

- 许可优先 CC0，其次 CC-BY；CC-BY 必须记录作者和来源
- 与项目风格匹配：低多边形、哑光、风格化，避免不必要的高模扫描件
- 家具单件尽量控制在几千面以内，动画必须能重定向到 Humanoid
- 下载完整资源：模型、textures、normal/roughness/AO、动画、预览图
- 动画下载 Mixamo 时优先 FBX Binary / Without Skin

## 执行流程

1. 明确素材用途、类别、目标目录和风格约束。
2. 搜索候选并检查许可、格式、面数、贴图、骨架。
3. 直接下载到目标目录；权限提示按上述 40 秒规则处理。
4. 校验文件不是 HTML 错误页，大小合理，压缩包能解压，模型可读取。
5. 整理目录，不覆盖已有用户文件；重名时加序号。
6. 生成简短来源记录到素材目录的 `SOURCE.txt`，包含名称、作者、URL、许可、下载日期。
7. 回 Unity 刷新导入，报告最终路径和仍需手动处理的事项。

## 禁止事项

- 不下载明确禁止再分发或许可不清的素材并声称可商用
- 不覆盖用户原始模型、贴图或 `.meta`
- 不把来源不明文件放进正式场景而不说明
- 找不到时不能无限重复同一请求，应换站点、换关键词或向用户报告阻塞
