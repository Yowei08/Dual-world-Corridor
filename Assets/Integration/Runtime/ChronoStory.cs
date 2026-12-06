using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Loaded with the two game scenes, including when the editor regenerates Map1.
public sealed class ChronoStory : MonoBehaviour
{
    [Serializable] class Entry { public string kind, node, title, body, pastTitle, pastBody; public string[] subtitles; }
    [Serializable] class Book { public string intro, dawn, past; public Entry[] entries; }
    const string Map = "Map1_Whitebox_Flow_v2";
    const float ConfirmSeconds = StoryEndingChoice.Duration;
    static readonly string[] Scopes={"Acoustic_Vista_Scope","Astral_Vista_Scope"};
    Book book;
    Font storyFont;
    readonly Dictionary<string,Transform>[] points = {new Dictionary<string,Transform>(),new Dictionary<string,Transform>()};
    readonly Transform[] players = new Transform[2];
    readonly HashSet<string> read = new HashSet<string>();
    readonly HashSet<string> seenPassages = new HashSet<string>();
    static readonly string[] RelicNodes = {"Fragment_01","Fragment_02","Fragment_03"};
    static readonly string[] RelicNames = {"共鸣之眼","刻度之心","初代之核"};
    string relicHint;
    string noteAnchor;
    Entry passage, lastPassage;
    int cue;
    float secondsLeft;
    Entry card;
    string message, prompt;
    float until, oldTime, chosenAt;
    bool third, bolt, modal, finished, startup;
    bool guideOpen;
    readonly Sprite[] guideFaces = new Sprite[2];
    int guideSide;
    readonly StoryEndingChoice choice = new StoryEndingChoice();
    bool past => choice.Past;
    Camera vista;
    float oldView, vistaUntil;
    Texture2D dawnArt, pastArt;
    public static bool Choosing {get; private set;}

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register(){
        Choosing=false;
        SceneManager.sceneLoaded -= Load;
        SceneManager.sceneLoaded += Load;
    }
    static void Load(Scene scene, LoadSceneMode mode){
        // 只在游戏场景（Map1）创建剧情系统；开始界面（Startup）不再生成「全馆剧情」对象，也不再画剧情面板
        if(scene.name!=Map)return;
        var obj=new GameObject("全馆剧情");
        SceneManager.MoveGameObjectToScene(obj,scene);
        obj.AddComponent<ChronoStory>().Prepare(scene);
    }
    void Prepare(Scene scene){
        book=JsonUtility.FromJson<Book>(Resources.Load<TextAsset>("ChronoStory/Text").text);
        storyFont=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","PingFang SC","Noto Sans CJK SC","Arial Unicode MS"},22);
        startup=scene.name=="Startup";
        if(startup)return;
        dawnArt=Resources.Load<Texture2D>("ChronoStory/Dawn");pastArt=Resources.Load<Texture2D>("ChronoStory/Past");
        foreach(var root in scene.GetRootGameObjects()){
            int side=root.name=="3DWorld"?1:root.name=="2DWorld"?0:-1;
            if(side<0)continue;
            foreach(var t in root.GetComponentsInChildren<Transform>(true)){
                if(!points[side].ContainsKey(t.name))points[side].Add(t.name,t);
                if(t.name==(side==1?"Player3D":"Player2D"))players[side]=t;
            }
            if (points[side].TryGetValue("RECEPTION", out var sign))
                DressReception(sign, side);
        }
        ManuscriptRegistry.ResetCounters();
        foreach (var entry in book.entries)
            if (entry.kind == "note" && points[1].TryGetValue(entry.node, out var spot))
                ManuscriptRegistry.Register(spot.GetComponent<ManuscriptItem>());
    }
    void DressReception(Transform sign, int side)
    {
        var lettering = sign.GetComponent<TextMesh>();
        var texture = Resources.Load<Texture2D>(side == 1
            ? "ChronoStory/ReceptionPresent" : "ChronoStory/ReceptionPast");
        if (!lettering || !texture) return;

        float width = side == 1 ? 3.66f : 6.55f;
        var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
            new Vector2(.5f, .5f), texture.width / width, 0, SpriteMeshType.FullRect);
        guideFaces[side] = sprite;
        var face = new GameObject("迎宾厅导览牌面", typeof(SpriteRenderer));
        face.layer = sign.gameObject.layer;
        face.transform.SetParent(sign, false);
        // The existing 3D caption sits above the centre of its stone backing.
        face.transform.localPosition = new Vector3(0, side == 1 ? -.31f : 0, -.015f);
        face.GetComponent<SpriteRenderer>().sprite = sprite;
        lettering.text = "";
    }
    int Side => WorldSwitchManage.Instance.nowWorld?1:0;
    float Distance(string node){
        int side=Side;
        if(!players[side])return float.PositiveInfinity;
        Vector3 target;
        if(points[side].TryGetValue(node,out var t) && t)target=t.position;
        else if(side==0 && points[1].TryGetValue(node,out t) && t){target=t.position;target.z=players[0].position.z;}
        else return float.PositiveInfinity;
        var delta=target-players[side].position;
        if(side==0)delta.z=0;
        return delta.magnitude;
    }
    void Say(string text,float seconds=5f){card=null;message=text;until=Time.unscaledTime+seconds;}
    void Open(Entry e){
        if(e.kind=="log"){
            if(e.subtitles==null || e.subtitles.Length==0)return;
            passage=lastPassage=e;
            seenPassages.Add(e.node);
            cue=0;
            secondsLeft=CueDuration();
            if(e.node!="Recording_03")BeginVista();
            return;
        }
        card=e;message=null;until=Time.unscaledTime+Mathf.Max(7,e.body.Length*.18f);
        if(e.kind=="note"){
            until = float.PositiveInfinity;
            if(read.Add(e.node) && points[1].TryGetValue(e.node,out var node)){
                var item=node.GetComponent<ManuscriptItem>();
                if(item) item.RecordReading();
                Vector3 here = players[Side].position;
                Transform counterpart = points[1].TryGetValue(noteAnchor, out var matched) ? matched : node;
                Vector3 present = Side == 1 ? here : counterpart.position + Vector3.up * .8f;
                Vector3 previous = Side == 0 ? here : new Vector3(here.x, here.y, players[0].position.z);
                CheckpointSystem.Save(present, previous, e.title);
            }
        }
    }
    bool SubtitleVisible => passage!=null && !guideOpen && !modal && Time.unscaledTime>=until;
    float CueDuration() => (passage==null || passage.subtitles==null || passage.subtitles.Length==0) ? 2.6f : Mathf.Clamp(0.8f + passage.subtitles[Mathf.Clamp(cue,0,passage.subtitles.Length-1)].Length * 0.19f, 2.6f, 7f);
    void AdvanceSubtitle(float elapsed){
        if(!SubtitleVisible)return;
        secondsLeft-=elapsed;
        if(secondsLeft>0)return;
        if(passage.subtitles==null || ++cue>=passage.subtitles.Length){passage=null;return;}
        secondsLeft=CueDuration();
    }
    void BeginVista(){
            ResetView();
            foreach(var c in Camera.allCameras)if(c.isActiveAndEnabled && c.orthographic==(Side==0) && c.targetTexture==null){vista=c;break;}
            if(vista){oldView=vista.orthographic?vista.orthographicSize:vista.fieldOfView;vistaUntil=Time.unscaledTime+3.5f;}
    }
    void ResetView(){
        if(vista){if(vista.orthographic)vista.orthographicSize=oldView;else vista.fieldOfView=oldView;}
        vista=null;
    }
    void LateUpdate(){
        if(!vista)return;
        float left=vistaUntil-Time.unscaledTime;
        if(left<=0 || !vista.isActiveAndEnabled){ResetView();return;}
        float k=Mathf.Clamp01(Mathf.Min(left,3.5f-left)*2);
        if(vista.orthographic)vista.orthographicSize=oldView*(1+.28f*k);
        else vista.fieldOfView=Mathf.Lerp(oldView,Mathf.Min(90,oldView+18),k);
    }
    void Update(){
        if(book==null || startup)return;
        AdvanceSubtitle(Time.deltaTime);
        if(modal){TerminalInput();return;}
        prompt="";
        bool press=MechanismInput.InteractDown;
        relicHint = "";
        if (card != null && card.kind == "note"){
            if (press || Input.GetKeyDown(KeyCode.Escape) || Distance(noteAnchor)>4.5f){
                card=null;until=0;
            }else prompt="[E / Esc] 合上手稿";
            return;
        }
        for (int i=0;i<RelicNodes.Length;i++){
            bool collected = i==0 ? AbilityState.DoubleJump : i==1 ? AbilityState.Echo : third;
            if (collected){
                // Each era has its own pickup mesh; a collected relic belongs to both eras.
                for(int world=0;world<2;world++)
                    if(points[world].TryGetValue(RelicNodes[i],out var twin) && twin && twin.gameObject.activeSelf)
                        twin.gameObject.SetActive(false);
                continue;
            }
            if (!points[Side].TryGetValue(RelicNodes[i],out var relic) || !relic || !relic.gameObject.activeInHierarchy) continue;
            float meters=Distance(RelicNodes[i]);
            if(meters<32f){
                float dx=relic.position.x-players[Side].position.x;
                relicHint=meters<=2f ? "[E] 拾取"+RelicNames[i] :
                    (Mathf.Abs(dx)<2f?"附近":dx>0?"前方":"后方")+" · "+RelicNames[i]+"  "+Mathf.CeilToInt(meters)+" 米";
            }
        }
        bool nearSign = Distance("RECEPTION") <= 5f;
        if (guideOpen && (!nearSign || guideSide != Side))
            guideOpen = false;
        if (nearSign)
        {
            if (press)
            {
                guideOpen = !guideOpen;
                guideSide = Side;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
                guideOpen = false;
            prompt = guideOpen ? "[E / Esc] 收起指南" : "[E] 阅读操作引导牌";
            return;
        }
        Entry closest=null;float distance=float.PositiveInfinity;
        string closestAnchor=null;
        foreach(var e in book.entries){
            float d=Distance(e.node);
            string anchor=e.node;
            if(e.node=="Manuscript_Winch_Wing" && Distance("Cliff_Manuscript")<d){
                anchor="Cliff_Manuscript"; d=Distance(anchor);
            }
            if(e.node=="Recording_03" && !seenPassages.Contains(e.node))d=Mathf.Min(d,Distance("Finale_Arena_Foyer"));
            if(e.kind=="log" && passage==null && !seenPassages.Contains(e.node) && d<7){Open(e);return;}
            if(d<4 && d<distance){distance=d;closest=e;closestAnchor=anchor;}
        }
        // The telescopes revisit the most recently opened passage.
        foreach(var scope in Scopes){
            float near=Distance(scope);
            if(near>=4 || near>=distance)continue;
            prompt="[E] 使用望远镜";
            if(!press)return;
            if(lastPassage!=null){
                Open(lastPassage);
                if(lastPassage.node=="Recording_03")BeginVista();
                return;
            }
            Say(scope==Scopes[0]?"云雾尽头，黄铜钟摆在工坊两翼之间缓缓摇动。":"透过镜筒，可以看见云崖外巨像背后的两道星环。");
            BeginVista();return;
        }
        float shard=Distance("Fragment_03"), latch=Side==1?Distance("Ending_Bolt_3D_Interact"):float.PositiveInfinity, console=Distance("Final_Console");
        if(!third && shard<3.6f){prompt="[E] 收取初代之核";if(press){third=true;Say("第三枚碎片 · 初代之核");for(int i=0;i<2;i++)if(points[i].TryGetValue("Fragment_03",out var f))f.gameObject.SetActive(false);}return;}
        if(!bolt && latch<3.4f && (latch<console || console>3.6f)){
            prompt="[E] 拔开内侧插销";
            if(press){bolt=true;if(points[1].TryGetValue("A4_3D_Ending_Bolt_Slide_07",out var pin))pin.localPosition+=Vector3.right*.8f;Say("插销滑出了锁孔。十年后，这扇门终于可以打开了。");}return;
        }
        if(console<4){
            prompt="[E] 检视中枢终端";
            if(press){
                if(!AbilityState.DoubleJump || !AbilityState.Echo || !third)Say("稳定器等待三枚碎片归位。");
                else if(!bolt)Say("门仍从内侧锁着。去现实一侧拔开插销。");
                else{modal=Choosing=true;choice.Open(Side==0);oldTime=Time.timeScale;Time.timeScale=0;ResetView();}
            }return;
        }
        if(closest!=null){
            if(closest==passage)return;
            prompt=closest.kind=="log"?"[E] 重看字幕":closest.kind=="note"?
                (read.Contains(closest.node)?"[E] 重读":"[E] 阅读")+closest.title:"[E] 检视展品";
            if(press){noteAnchor=closestAnchor;Open(closest);}
        }
    }
    void TerminalInput(){
        if(finished){if(Time.unscaledTime-chosenAt>2 && Input.GetKeyDown(KeyCode.Return)){CloseTerminal();SceneManager.LoadScene("Startup");}return;}
        if(Input.GetKeyDown(KeyCode.Escape)){CloseTerminal();return;}
        if(choice.Step(Input.GetKeyDown(KeyCode.Q),Input.GetKey(KeyCode.E),Time.unscaledDeltaTime)){
            finished=true;chosenAt=Time.unscaledTime;
        }
    }
    void CloseTerminal(){if(modal)Time.timeScale=oldTime;modal=Choosing=false;finished=false;}
    void OnDestroy(){if(modal)CloseTerminal();ResetView();foreach(var face in guideFaces)if(face)Destroy(face);}
    void OnGUI(){
        if(book==null)return;
        float scale=Mathf.Min(Screen.width/1100f,Screen.height/640f);
        if(scale<=0)return;
        var prev=GUI.matrix;
        GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-1100*scale)/2,(Screen.height-640*scale)/2),Quaternion.identity,Vector3.one*scale);
        var style=new GUIStyle(GUI.skin.label){fontSize=20,wordWrap=true,alignment=TextAnchor.MiddleLeft};
        if(storyFont)style.font=storyFont;
        if(startup){Panel(15,244,430,305,"云端博物馆  ·  23:59",book.intro,style);}
        else if(modal){
            var art=past?pastArt:dawnArt;
            float progress=finished?Mathf.Clamp01((Time.unscaledTime-chosenAt)/2f):0f;
            float inset=past?50f*progress:0;
            GUI.DrawTexture(new Rect(0,0,1100,640),Texture2D.blackTexture);
            if(art)GUI.DrawTexture(new Rect(inset,inset*.58f,1100-2*inset,640-1.16f*inset),art,ScaleMode.ScaleAndCrop);
            if(finished && !past && progress<1){
                Color saved=GUI.color;GUI.color=new Color(1,.83f,.54f,.40f*(1-progress));
                GUI.DrawTexture(new Rect(0,0,1100,640),Texture2D.whiteTexture);GUI.color=saved;
            }
            string title=past?"往昔  ·  永恒画框":"现实  ·  余烬与新生";
            string text=finished?(past?book.past:book.dawn)+"\n\n[Enter] 返回标题":(past?"留在开馆前夜。所有指针归零，掌声定格。":"开启温和分流。接纳 0.3% 的波动，推门迎向朝阳。")+"\n\n[Q] 切换预览      [Esc] 离开\n长按 [E] 1.2 秒确认    "+Mathf.Min(100,Mathf.FloorToInt(100*choice.Held/ConfirmSeconds))+"%";
            Panel(120,finished?168:350,860,finished?430:230,title,text,style);
        }else{
            if(guideOpen){
                DrawGuide(
                    "移动　　现实用 W A S D，过去用 A / D 横向移动。\n"+
                    "跳跃　　按空格起跳。解锁二段跳后，在空中再按一次。\n"+
                    "切换　　按 Q 往返今昔。回到现实时，脚下要有对应平台。\n"+
                    "互动　　靠近后按 E 阅读、拾取、浇水或操作机关。\n"+
                    "挥砍　　按鼠标左键攻击；在现实中靠近悬链可以砍断它。\n"+
                    "残影　　解锁后，在过去踩住踏板，按鼠标右键留下残影。",style);
            }else if(Time.unscaledTime<until){
                bool old=Side==0 && card!=null && !string.IsNullOrEmpty(card.pastTitle);
                string title=card==null?"中枢记录":old?card.pastTitle:card.title;
                string body=card==null?message:old?card.pastBody:card.body;
                if(card!=null && card.kind=="note")title+="    "+read.Count+" / 4";
                Panel(170,402,760,175,title,body,style);
            }
            if(SubtitleVisible && passage.subtitles!=null && cue>=0 && cue<passage.subtitles.Length)DrawSubtitle(passage.subtitles[cue],style,320f+Screen.height/(2f*scale));
            if(!guideOpen && !string.IsNullOrEmpty(prompt))Panel(408,SubtitleVisible?507:576,284,48,prompt,"",style);
            if(!SubtitleVisible && !guideOpen && !string.IsNullOrEmpty(relicHint) && (card==null || Time.unscaledTime>=until)){
                style.alignment=TextAnchor.MiddleRight;
                var rect=new Rect(730,560,350,44);
                style.normal.textColor=Color.black;
                GUI.Label(new Rect(rect.x+1,rect.y+2,rect.width,rect.height),relicHint,style);
                style.normal.textColor=new Color(1,.91f,.68f);
                GUI.Label(rect,relicHint,style);
            }
        }GUI.matrix=prev;
    }
    static void DrawSubtitle(string line, GUIStyle baseStyle, float viewportBottom)
    {
        var style = new GUIStyle(baseStyle){
            fontSize=16, fontStyle=FontStyle.Normal, alignment=TextAnchor.MiddleCenter,
            padding=new RectOffset(), wordWrap=true, richText=false
        };
        var content=new GUIContent(line);
        const float width=800f;
        float height=Mathf.Max(24f, style.CalcHeight(content,width));
        var rect=new Rect((1100f-width)/2f,viewportBottom-32f-height,width,height);
        style.normal.textColor=new Color(0.04f,0.04f,0.06f,0.92f);
        foreach(var offset in SubtitleOutline)
            GUI.Label(new Rect(rect.position+offset,rect.size),content,style);
        style.normal.textColor=Color.white;
        GUI.Label(rect,content,style);
    }
    static readonly Vector2[] SubtitleOutline={Vector2.left,Vector2.right,Vector2.up,Vector2.down};
    static void DrawGuide(string text, GUIStyle style)
    {
        const float width = 560f, padding = 16f, header = 36f;
        const float innerWidth = width - 2 * padding;
        style.fontSize = 18;
        var content = new GUIContent(text);
        float bodyHeight = Mathf.Ceil(style.CalcHeight(content, innerWidth));
        float height = header + bodyHeight + padding;
        float x = 1100f - width - 18f, y = 640f - height - 18f;
        var saved = GUI.color;
        GUI.color = new Color(.055f, .10f, .14f, .64f);
        GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
        GUI.color = saved;
        style.fontStyle = FontStyle.Bold;
        style.normal.textColor = new Color(1f, .88f, .65f);
        GUI.Label(new Rect(x + padding, y + 5, 240, 28), "入馆操作指南", style);
        style.fontStyle = FontStyle.Normal;
        style.normal.textColor = Color.white;
        style.alignment = TextAnchor.MiddleRight;
        GUI.Label(new Rect(x + width - padding - 150, y + 5, 150, 28), "E / Esc  收起", style);
        style.alignment = TextAnchor.UpperLeft;
        GUI.Label(new Rect(x + padding, y + header, innerWidth, bodyHeight), content, style);
    }

    static void Panel(float x,float y,float w,float h,string title,string body,GUIStyle style){
        var color=GUI.color;GUI.color=new Color(.055f,.075f,.12f,.94f);GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);GUI.color=color;
        style.fontStyle=FontStyle.Bold;style.normal.textColor=new Color(1,.82f,.50f);
        GUI.Label(new Rect(x+20,y+9,w-40,34),title,style);
        style.fontStyle=FontStyle.Normal;style.normal.textColor=Color.white;
        if(!string.IsNullOrEmpty(body))GUI.Label(new Rect(x+20,y+48,w-40,h-52),body,style);
    }
}

internal sealed class StoryEndingChoice
{
    internal const float Duration = 1.2f;
    internal bool Past { get; private set; }
    internal float Held { get; private set; }
    bool armed;
    internal void Open(bool previewPast){Past=previewPast;Held=0;armed=false;}
    internal bool Step(bool toggle,bool pressing,float elapsed){
        if(toggle){Open(!Past);return false;}
        if(!pressing){Held=0;armed=true;return false;}
        if(!armed)return false;
        Held+=elapsed;
        if(Held<Duration)return false;
        armed=false;
        return true;
    }
}
