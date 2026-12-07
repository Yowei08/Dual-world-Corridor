# Boss 攻击 / 护盾特效 · 手绘版（2D 序列帧 + 3D 卡片/球壳与粒子）

`Dual-world Corridor` 的 Boss 攻击三招 + 护盾三阶段，**手绘风格**重做，2D 与 3D 两套都已完成并接进配置。
原来的发光风格素材已全部删除，现在工程里只剩手绘这一套实现。

---

## 1. 现在生效的是哪几套

`Assets/Resources/BossVfxConfig.asset` 六个槽位：

| 槽位 | 指向 | 说明 |
|---|---|---|
| attack1Vfx2D | `Attack1_HD_2D.prefab` | 粗激光破坏光线 |
| attack2Vfx2D | `Attack2_HD_2D.prefab` | 方形蓝色矩阵爆炸 |
| attack3Vfx2D | `Attack3_HD_2D.prefab` | 金色激光攻击横截面 |
| attack1Vfx3D | `BossAttack1_HD_3D.prefab` | 粗激光 + 手绘卡片/粒子 |
| attack2Vfx3D | `BossAttack2_HD_3D.prefab` | 矩阵方壳 + 卡片/粒子 |
| attack3Vfx3D | `BossAttack3_HD_3D.prefab` | 金色激光 + 卡片/粒子 |

### 护盾（`Assets/Resources/BossProtectConfig.asset`）

三阶段 = 血量 3 绿 / 2 黄 / 1 红，每阶段 2D + 3D 各一套，共 6 个槽位：

| 槽位 | 指向 | 阶段 |
|---|---|---|
| green2D / green3D | `BossProtect_Green_HD_2D / _3D` | 血量 3（完好，1 条细裂） |
| yellow2D / yellow3D | `BossProtect_Yellow_HD_2D / _3D` | 血量 2（5 条裂痕） |
| red2D / red3D | `BossProtect_Red_HD_2D / _3D` | 血量 1（9 条裂痕，最残） |

护盾契约（`Boss.RefreshProtect`）：**直径 20 单位**、以原点为球心，代码按
`localPosition=(0, heightOffset=8, 0)`、`localScale=scale=1` 挂到 boss 下；2D 用 SortingOrder 10，8 帧 @12fps。

---

## 2. 契约（两套都遵守）

`BossAttack.SpawnVfx()` 把 prefab **按原点放置、`localScale = vfxScale`、不做等比缩放**，所以资源本身必须 1:1 等于判定框，且**流动方向是本地 −X**。

| 技能 | 判定框尺寸 | 2D 资源 | 3D 资源 |
|---|---|---|---|
| 攻击1 | 200 × 10 × 10（沿世界 −X） | 2000×100 px @ PPU 10 → 200×10 单位 | 沿 X 长 200，截面 10×10 |
| 攻击2 | 30 × 30 × 30（场地中心） | 600×600 px @ PPU 10 → **缩放 0.5 → 30×30 单位** | 30×30×30 立方 |
| 攻击3 | 5 × 5 × 50（沿世界 −Z） | 300×300 px @ PPU 30 → **缩放 0.8 → 8×8 单位** | 沿 X 长 50，截面 5×5；脚本把 −X 转到 −Z |

> 2D 的视觉大小由 `HandDrawnBossVfxSetup.cs` 里 `Spec.SpriteScale` 控制（缩放挂在子物体上，
> 因为 `SpawnVfx` 会覆盖根节点的 localScale）：
> 攻击1 = 1（贴图原生就是 200×10，与判定框一致）；攻击2 = 0.5（原本 60×60 会溢出判定框一倍，现在正好 30×30）；
> 攻击3 = 0.8（10×10 → 8×8，判定框是 5×5）。
> 3D 的卡片/光晕会略微外溢（如攻击1 的爆点卡片探出端点约 10 单位），属于光晕外扩，正常。

---

## 3. 手绘感怎么来的

不是套滤镜，而是从底层画：

1. **抖动墨线** —— 每条线沿法线做平滑噪声扰动，线宽带起收笔锥度，同一根线双描两遍。
2. **笔触排线** —— 区域内随机撒带锥度的短笔触（平行长直线会被读成条纹）。
3. **水彩晕染** —— 色块模糊后用低频噪声调制透明度与色浓，边缘不规则、浓淡不均。
4. **纸张颗粒** —— 着色区域内叠细颗粒，模拟纸纹吃色。
5. **逐帧重画（boil）** —— 2D 每帧换种子重画线条抖动；尺寸/亮度这类形状参数才走平滑曲线。

3D 侧的对应做法：
- 手绘贴图做成**卡片/长条网格**（交叉双面，任何角度都有体积感），UV 随时间滚动做流动；
- 叠**粒子系统**做火花、余烬、墨点、墨烟、方块碎片、光尘；
- 配**点光**让特效对场景有照明反馈；
- 用 **Animator 循环脉冲**驱动炮口/爆点/光晕/方壳/冲击环的缩放与旋转；
- 护盾另有**球壳 + Fresnel 边缘光**（`_RimColor/_RimIntensity/_RimAlpha/_RimPower`）出"能量罩"的泡壳轮廓。

### UV 滚动方向（踩过的坑）

着色器里是 `uv += _Scroll.xy * _Time.y`，**正值 = 纹理朝 −X 方向移动**。
光束从 boss 端（+X）往外射，所以所有光束材质的 `_Scroll.x` 必须是**正数**；
写成负值会导致流光倒着走。改完材质记得重跑构建菜单，否则资产不会更新。

---

## 4. 着色器

`Assets/Art/Boss/BossAttack/3D_HandDrawn/Shaders/HandDrawnVfx.shader`（`DualWorld/VFX/HandDrawn`）

- URP 无光照、双面（`Cull Off`）、`ZWrite Off`；
- **混合模式由材质参数决定**：`_SrcBlend/_DstBlend` = (5,1) 加法发光，(5,10) 普通透明；
- `_Scroll`：UV 滚动速度（uv/秒），光束靠它流动；
- `_Color` 是 HDR 染色，`_Intensity` 整体亮度，`_AlphaPow` 控制边缘软硬；
- 吃粒子顶点色（`COLOR`），所以同一个 shader 既能给 Mesh 卡片也能给粒子精灵用。

**两个坑（已踩过，写在文件头注释里）**：
1. 这个 Unity 版本的 ShaderLab 解析器**不接受 `[Tooltip("...")]`**，会报 `Parse error`；
2. 着色器源码的 Properties 区**不能出现中文**。

任一触发都会让 `isSupported = false`、`Shader.Find()` 返回 null，材质全部创建失败。

---

## 5. 重新生成 / 重新接入

### 2D 序列帧
```powershell
python Tools/VfxGen/boss_attack_handdrawn.py --sheet          # 约 100 秒
python Tools/VfxGen/boss_attack_handdrawn.py --only 2         # 只出一套
```
菜单 **Tools → Boss手绘攻击特效一键接入 (2D序列帧+动画+prefab)**：写导入设置、Clips、Prefabs 并自校验，
最后自动重新挂一次 `BossVfxConfig` 的 2D 槽位（prefab 是"删了重建"，GUID 会变）。
菜单 **Tools → Boss特效槽位挂载 (2D手绘)**：单独把三个 2D 槽位指向手绘版。

### 护盾
```powershell
python Tools/VfxGen/handdrawn_shield.py            # 24 帧 2D + 4 张 3D 贴图，约 46 秒
python Tools/VfxGen/handdrawn_shield.py --only tex # 只出 3D 贴图
```
菜单 **Tools → Boss手绘护盾特效一键构建 (2D序列帧+3D球壳)**：建 2D clips/prefabs + 3D 球壳/材质/粒子/prefab，并挂 6 个槽位。
菜单 **Tools → Boss手绘护盾渲染检查图**：三阶段 3D 护盾渲染成 PNG 到 `Tools/VfxGen/previews/shield_check_*.png`。

### 2D 攻击的视觉缩放

`HandDrawnBossVfxSetup.cs` 的 `Spec.SpriteScale` 控制整体视觉大小：贴图挂在**子物体**上再缩放，
因为 `BossAttack.SpawnVfx` 会把**根节点** localScale 强制设成 `vfxScale`，缩根节点会被覆盖掉。
当前攻击3 = `0.8`（10×10 单位 → 8×8），其余为 1。

### 3D 贴图 + prefab
```powershell
python Tools/VfxGen/handdrawn_3d_tex.py --sheet               # 约 5 秒，20 张
```
菜单 **Tools → Boss手绘3D特效一键构建 (手绘卡片+粒子)**：建材质/网格/动画/prefab 并挂 3D 槽位。
菜单 **Tools → Boss手绘特效渲染检查图 (3D)**：把三套 3D 真渲染成 PNG 到 `Tools/VfxGen/previews/3d_check_A*.png`。

两个生成器都是**确定性**的：同 `--seed` 重跑，PNG 字节一致。审阅图与清单默认写到 `Tools/VfxGen/previews/`，**不要放进 `Assets/`**。

---

## 6. 目录

```
Assets/Art/Boss/
  BossAttack/
    2D_HandDrawn/                   # 2D 序列帧（原 2D/ 已删除）
      Attack1|2|3/*_HD_00..05.png
      Clips/Attack{1,2,3}_HD_2D_Clip.anim + .controller
    3D_HandDrawn/                   # 3D 手绘特效资产
      Textures/                     # 20 张（光束/卡片/粒子，含冷色与金色变体）
      Materials/                    # 21 个材质
      Meshes/                       # 6 个程序化网格
      Clips/                        # 3 套脉冲动画 + controller
      Shaders/HandDrawnVfx.shader   # 攻击与护盾共用
    Prefabs/Attack{1,2,3}_HD_2D.prefab, BossAttack{1,2,3}_HD_3D.prefab
  BossProtect_HandDrawn/            # 护盾（原 BossProtect/ 已删除）
    2D/{Green,Yellow,Red}/<Color>_HD_00..07.png   # 512 @ PPU 25.6 = 直径 20
    3D/Textures|Materials|Meshes
    Clips/                          # 每色 2D 序列帧 + 3D Idle 动画
    Prefabs/BossProtect_{Green,Yellow,Red}_HD_{2D,3D}.prefab
Assets/Editor/
  HandDrawnBossVfxSetup.cs          # 2D 攻击接入 + 视觉缩放 + 槽位挂载
  HandDrawnBossVfx3DBuilder.cs      # 3D 攻击构建 + 渲染检查
  HandDrawnBossShieldBuilder.cs     # 护盾构建（2D+3D）+ 渲染检查
Tools/VfxGen/
  boss_attack_handdrawn.py          # 2D 攻击生成器（含手绘库）
  handdrawn_3d_tex.py               # 3D 攻击贴图生成器（复用同一手绘库）
  handdrawn_shield.py               # 护盾生成器（2D 帧 + 3D 贴图）
  previews/                         # 审阅图 + manifest
```

---

## 7. 预算

| 项 | 数值 |
|---|---|
| 2D 攻击 PNG | 约 4.1 MB / 显存约 15 MB（未压缩 RGBA32，无 mipmap） |
| 3D 攻击贴图 | 约 0.65 MB |
| 护盾 2D | 24 帧 512×512，约 9.6 MB / 显存约 24 MB（未压缩） |
| 护盾 3D | 4 张贴图约 0.18 MB，每套 5 个渲染层（3 层球壳 + 核心 + 光尘粒子）+ 1 盏点光 |
| 3D 攻击单套运行时 | 5~7 个 MeshRenderer、3~4 组粒子（上限 490~890 粒子）、1 盏点光、1 个 Animator |

2D 不压缩是刻意的：大面积低对比度渐变，DXT/BC 会出色带。要压缩改两个 builder 里的
`imp.textureCompression` 即可，显存降到约 1/4。护盾 2D 是 24 张 512²，压缩收益最大。

---

## 8. 已知取舍 / 未验证项

- **循环接缝**：Attack2/Attack3 由小到大，第 6 帧回到第 1 帧是"重新起爆"，读作脉冲循环；要真正连续的呼吸循环需要重画首尾帧参数。
- **3D 粒子的观感只能在动起来后判断**：静态渲检图里粒子偏暗偏少，实机播放才是真实表现，需要在 Boss 战里确认密度与节奏。
- **渲染检查不是游玩态**：检查图用临时相机 + 专用 Layer 剔除渲染，只验证"贴图/材质/卡片/粒子能出图、比例正确"，**未做 Boss 战实机播放验证**。
- **旧素材已清空**：攻击的 `2D/`（52 文件 2.04 MB）、`3D/`（80 文件 1.5 MB）、
  `Attack{1,2,3}_2D.prefab`、`BossAttack{1,2,3}_*_3D.prefab`，以及护盾的 `BossProtect/`（131 文件 10.2 MB），
  合计约 18.7 MB 已删除；每次删除前都做过反向依赖检查，外部引用数均为 0。工程有 git，可回滚。
- **3D 护盾的观感靠加法多层叠加**：三层球壳（六边形/斜网/Fresnel 边缘）前后两面都会被画到，
  单层透明度必须压得很低，否则整颗球会糊成白色。改参数时要一起看，别只调一层。
- **渲染检查不是游玩态**：检查图用临时相机 + 专用 Layer 剔除渲染，只验证贴图/材质/卡片/球壳/粒子能出图、
  尺寸正确；Animator 的旋转与脉动在编辑模式下不跑，**未做 Boss 战实机播放验证**。
- 场景内**没有 Bloom/后处理**，发光靠贴图本身柔和的透明度衰减；若要更"发光"，加一个 Bloom Volume 的提升最明显（未擅自加，会改变全场景观感）。
