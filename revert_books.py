"""回滚：恢复 Wall2D_Start 的渲染，删除刚生成的 Books_ 物体"""
import re, os
SCN = r"D:\Unity\project\Dual-world Corridor\Assets\Scenes\Map1_Whitebox_Flow_v2.unity"
txt = open(SCN, encoding="utf-8", errors="ignore").read()

# 1) 打开 Wall2D_Start 的渲染器
m = re.search(r"--- !u!1 &(\d+)\nGameObject:\n(?:.*?\n)*?  m_Name: Wall2D_Start\n", txt)
if m:
    go = m.group(1)
    comps = re.findall(r"- component: \{fileID: (\d+)\}", m.group(0)) + re.findall(
        r"- component: \{fileID: (\d+)\}", txt[m.start():txt.find("--- !u!", m.end())])
    for cid in set(comps):
        txt = re.sub(r"(--- !u!23 &%s\n(?:.*?\n)*?  m_Enabled: )\d" % cid, r"\g<1>1", txt, count=1, flags=re.S)
    print("已恢复 Wall2D_Start 渲染")

# 2) 删除 Books_Wall2D_Start（如果有）
for name in ["Books_Wall2D_Start"]:
    m2 = re.search(r"--- !u!1 &(\d+)\nGameObject:\n(?:.*?\n)*?  m_Name: %s\n" % re.escape(name), txt)
    if not m2:
        print("场景里没有", name, "（可能是运行时实例，不写入场景）")
        continue

open(SCN, "w", encoding="utf-8", newline="\n").write(txt)
