using System;
using System.Text.RegularExpressions;
using Lunhui.Protocol;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lunhui
{
    public sealed partial class PrototypeApp : MonoBehaviour
    {
        public static readonly string[] Careers = { "无坚不摧", "金刚护体", "行动敏捷" };
        private static readonly string[] CareerRoles = { "攻 · 重击", "防 · 盾壁", "敏 · 双刃" };
        private static readonly string[] CareerLore = { "重击破阵，造成强力伤害。", "护体坚守，承受伤害并反击。", "迅捷双刃，专攻敌方弱点。" };
        private const string SavePrefix = "Lunhui.NativePrototype.v1.";
        public PrototypeState State { get; private set; }
        private ChapterDirector chapters;
        private PrototypeState chaptersState;
        /// <summary>存档被重新加载或切换后，章节判定必须跟着新存档重建。</summary>
        public ChapterDirector Chapters
        {
            get
            {
                if (State != null && (chapters == null || !ReferenceEquals(chaptersState, State)))
                    Chapters = new ChapterDirector(new OfflineChapterProgress(State));
                return chapters;
            }
            private set { chapters = value; chaptersState = State; }
        }
        public string CurrentPage { get; private set; }
        public bool DemoMode { get; private set; }
        public bool SuppressPersistence { get; set; }
        public PrototypeWorld World { get; private set; }
        public AdventureCombat Combat { get; private set; }
        public IGameNetworkSession Network { get; private set; }
        public RectTransform PageRoot => page;
        /// <summary>全屏演出（章节首通卡、Boss 登场）挂在 stage 上，页面重建不会把它们一起销毁。</summary>
        public RectTransform StageRoot => stage;
        private RectTransform safe, stage, page, modal, toastRoot;
        private string settingsReturn = "login";
        private Text toastText, hintText;
        private float toastUntil;
        private string nicknameDraft = "";
        private int draftCareer;
        private bool draftMale;
        private bool photoMode;
        private CharacterAppearance appearanceDraft;
        private bool appearanceEditing;
        private string appearanceReturn;
        private int appearanceTab;
        private bool ready;
        private Rect lastSafe;
        private Vector2 lastScreen;
        private readonly SaveThrottle saveThrottle = new SaveThrottle();
        private int auraQuality = -1, auraEnhance = -1;

        private void Awake()
        {
            State = Load(false);
            saveThrottle.Bind(WriteSave);
            nicknameDraft = State.Nickname;
            draftCareer = State.Career;
            draftMale = State.UseMaleModel;
            UiKit.Font = Resources.Load<Font>("Fonts/NotoSansSC-Variable");
            if (!UiKit.Font) UiKit.Font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "PingFang SC", "Arial" }, 24);
            if (!FindObjectOfType<EventSystem>()) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            BuildCanvas();
            World = PrototypeWorld.Create();
            TownLife.Create(World);
            Network = new OfflineGameNetworkSession();
            Network.Connect("offline://prototype");
            Combat = gameObject.AddComponent<AdventureCombat>();
            Combat.Bind(World,State,Save,Toast);
            Combat.BindChapters(() => Chapters);
            LifeSystem.Attach(World, Combat, State, Save, Toast);
            if (LifeSystem.Instance != null)
            {
                LifeSystem.Instance.FishingStarted += OpenFishing;
                LifeSystem.Instance.CookingRequested += OpenCooking;
            }
            Combat.EnsureOfflineCombatAudio(transform);
            TownQuestHooks.OpenDialog = OpenNpcDialog;
            ready = true;
            ApplySettings();
            ShowPage("login");
        }

        private void BuildCanvas()
        {
            var canvasObject = new GameObject("MobileCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            safe = UiKit.Rect(canvas.transform, "SafeArea", 0, 0, 0, 0);
            safe.pivot = new Vector2(.5f, .5f);
            stage = UiKit.Rect(safe, "MobileStage_1280x720", 0, 0, 1280, 720);
            stage.anchorMin = stage.anchorMax = new Vector2(.5f,.5f);
            stage.pivot = new Vector2(.5f,.5f);
            FitScreen();
        }

        private void FitScreen()
        {
            if (!safe || Screen.width == 0 || Screen.height == 0) return;
            Rect area = Screen.safeArea;
            lastSafe = area; lastScreen = new Vector2(Screen.width, Screen.height);
            safe.anchorMin = new Vector2(area.xMin/Screen.width, area.yMin/Screen.height);
            safe.anchorMax = new Vector2(area.xMax/Screen.width, area.yMax/Screen.height);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            float scale = Mathf.Min(area.width/1280f, area.height/720f);
            stage.localScale = Vector3.one * scale;
            stage.anchoredPosition = Vector2.zero;
        }

        public void ShowPage(string name)
        {
            if (!ready) return;
            if (name == "mountain") name = "mountains";
            if (name == "pet") name = "pets";
            string[] allowed = { "login", "character", "home", "mountains", "equipment", "inventory", "pets", "guild", "community", "titles", "chapters", "shop", "talent", "settings" };
            if (Array.IndexOf(allowed, name) < 0) throw new ArgumentException("Unknown page: " + name);
            CloseDialog();
            if (page) { page.gameObject.SetActive(false); Destroy(page.gameObject); }
            if (toastRoot) { toastRoot.gameObject.SetActive(false); Destroy(toastRoot.gameObject); }
            CurrentPage = name;
            World.SetMove(Vector2.zero);
            World.SetMode(name, name == "character" ? draftCareer : State.Career);
            World.SetFemale(!(name == "character" ? draftMale : State.UseMaleModel));
            World.SetAppearance(State.Appearance);
            World.SetPet(State.ActivePet);
            Combat.SetRealm(World.RealmIndex);
            Combat.SetRunning(name == "home");
            page = UiKit.Rect(stage, "Page_" + name, 0, 0, 1280, 720);
            if (name != "login" && name != "character" && name != "home")
            {
                UiKit.Backdrop(page, BackdropFor(name));
                // 水彩背景上直接排字会糊，垫一层薄奶油雾把对比度拉回来。
                UiKit.Panel(page, "ContentMist", 0, 104, 1280, 528, new Color32(255, 250, 240, 96));
            }
            switch (name)
            {
                case "login": Login(); break;
                case "character": Character(); break;
                case "home": Home(); break;
                case "mountains": Shell("六大宝山"); if (OnlineMode) NativeSocialPages.BuildMountains(page, this); else MountainPage.Build(page, this); break;
                case "equipment": Shell("行囊 · 装备"); if (OnlineMode) NativeGrowthPages.BuildEquipment(page, this); else EquipmentPage.Build(page, this); break;
                case "inventory": Shell("行囊"); NativeGrowthPages.BuildInventory(page, this); break;
                case "pets": Shell("宝宝"); if (OnlineMode) NativeGrowthPages.BuildPets(page, this); else PetPage.Build(page, this); break;
                case "guild": Shell("盟会"); if (OnlineMode) NativeSocialPages.BuildGuild(page, this); else Guild(); break;
                case "community": Shell("同游"); if (OnlineMode) NativeCommunityPages.Build(page, this); else OfflineNotice("同游需要连接账号", "登录后可与其它旅人聊天、结伴同行。"); break;
                case "titles": Shell("称号"); if (OnlineMode) NativeGrowthPages.BuildTitles(page, this); else OfflineNotice("称号需要连接账号", "登录后可查看与佩戴称号。"); break;
                case "chapters": Shell("章节"); ChapterPages.Build(page, this); break;
                case "shop": Shell("市集"); ShopPage.Build(page, this); break;
                case "talent": Shell("天赋 · 参悟"); TalentPage.Build(page, this); break;
                case "settings": Shell("设置"); Settings(); break;
            }
            if (name != "login" && name != "character") Navigation();
            var pageFade = page.gameObject.GetComponent<PageFadeIn>();
            if (!pageFade) pageFade = page.gameObject.AddComponent<PageFadeIn>();
            pageFade.Restart();
            toastRoot = UiKit.Panel(stage, "Toast", name=="home"?400:360, name=="home"?182:575, name=="home"?480:560, 48, new Color32(255,248,232,255));
            toastText = UiKit.Label(toastRoot, "", 18, 0, name=="home"?444:524, 48, 22, UiKit.Ink, TextAnchor.MiddleCenter);
            toastRoot.gameObject.SetActive(false);
        }

        private static string BackdropFor(string page)
        {
            switch (page)
            {
                case "chapters":
                case "talent": return "Art/Ui/bg_sky_night";
                case "guild":
                case "shop":
                case "titles": return "Art/Ui/bg_sky_dusk";
                default: return "Art/Ui/bg_sky_day";
            }
        }

        private void Login()
        {
            UiKit.Panel(page, "LoginShade", 0, 0, 570, 720, new Color32(255, 247, 230, 238));
            UiKit.Label(page, "轮回", 76, 72, 440, 144, 76, UiKit.Ink);
            UiKit.Label(page, "在线", 84, 202, 360, 58, 44, UiKit.Gold);
            UiKit.Panel(page,"BrandRule",84,281,76,3,UiKit.Gold);
            UiKit.Label(page, "踏上穿越七界的全新旅程", 84, 308, 520, 46, 29, UiKit.Ink);
            UiKit.Label(page, "隔世小镇", 1010, 60, 210, 42, 26, Color.white, TextAnchor.MiddleRight);
            UiKit.Label(page, "七界之约", 950, 103, 270, 30, 20, Color.white, TextAnchor.MiddleRight);
            UiKit.Button(page, "OnlineLogin", "账号登录", 84, 396, 402, 66, OpenOnlineLogin, true);
            UiKit.Button(page, "EnterGame", string.IsNullOrEmpty(State.Nickname) ? "本地启程" : "本地继续 · " + State.Nickname, 84, 484, 402, 58, () => Enter(false));
            UiKit.Button(page, "EnterDemo", "系统试玩 · 65 级", 84, 564, 402, 54, () => Enter(true));
            UiKit.Button(page, "SelectServer", "区服 · " + GameServerSettings.Load().Name, 84, 628, 402, 40, OpenServerSettings);
            UiKit.Label(page, "原型 " + Application.version, 84, 676, 300, 26, 18, UiKit.Muted);
            UiKit.IconButton(page, "LoginSettings", "settings", "设置", 1170, 630, () => {settingsReturn="login";ShowPage("settings");});
        }

        public void Enter(bool demo)
        {
            LeaveOnlineSession();
            int selectedServer = State.Server;
            DemoMode = demo;
            State = Load(demo);
            State.Server = selectedServer;
            Chapters = new ChapterDirector(new OfflineChapterProgress(State));
            nicknameDraft = State.Nickname;
            draftCareer = State.Career;
            draftMale = State.UseMaleModel;
            World.SetRealm(0);
            Combat.Bind(World,State,Save,Toast);
            if (LifeSystem.Instance != null) LifeSystem.Instance.Rebind(State, Save, Toast);
            ShowPage(string.IsNullOrEmpty(State.Nickname) || demo ? "character" : "home");
        }

        private void Character()
        {
            var orbit = UiKit.Panel(page,"CharacterOrbit",100,118,642,470,new Color(0,0,0,0));
            orbit.GetComponent<Image>().raycastTarget=true;
            orbit.gameObject.AddComponent<CharacterOrbit>().World=World;
            UiKit.IconButton(page, "BackToLogin", "back", "返回", 40, 30, () => ShowPage("login"));
            UiKit.Label(page, "选择你的道路", 116, 30, 460, 56, 33, Color.white);
            UiKit.Label(page, DemoMode ? "系统试玩 · 独立存档" : "初入轮回", 924, 38, 308, 42, 23, Color.white, TextAnchor.MiddleRight);
            UiKit.Card(page, "CharacterShade", 792, 118, 440, 488, new Color32(255, 247, 230, 240));
            UiKit.Label(page, CareerRoles[draftCareer], 824, 146, 380, 34, 22, UiKit.Gold);
            UiKit.Label(page, Careers[draftCareer], 824, 196, 380, 66, 42, UiKit.Ink);
            UiKit.Label(page, CareerLore[draftCareer], 824, 277, 376, 44, 25, UiKit.Muted);
            string[] attrs = { "攻击", "守御", "敏捷" };
            float[][] strengths = { new[]{.94f,.45f,.65f}, new[]{.52f,.96f,.38f}, new[]{.67f,.48f,.96f} };
            for (int i=0;i<3;i++)
            {
                UiKit.Label(page, attrs[i], 824, 342+i*46, 70, 30, 22, UiKit.Muted);
                UiKit.Bar(page, "CareerStat"+i, 911, 354+i*46, 260, 6, strengths[draftCareer][i], i==draftCareer?UiKit.Gold:UiKit.Jade);
            }
            var input = UiKit.Input(page, "Nickname", nicknameDraft, "输入昵称", 824, 508, 306, 58);
            input.onValueChanged.AddListener(value => nicknameDraft=value);
            UiKit.IconButton(page,"RandomName","diamond","随机昵称",1144,508,()=> { string[] names={"听雨","归舟","照夜","云岫","清越","逐风"}; nicknameDraft=names[UnityEngine.Random.Range(0,names.Length)]; input.text=nicknameDraft; });
            for (int i=0;i<3;i++)
            {
                int career=i;
                UiKit.Button(page, "Career"+i, Careers[i], 40+i*240, 622, 222, 62,
                    () => { draftCareer=career; ShowPage("character"); }, draftCareer==i);
            }
            UiKit.Button(page,"CreateCharacter","踏入轮回",824,622,376,62,CreateCharacter,true);
            UiKit.Button(page,"FemaleAppearance","女侠",210,554,144,44,()=>{draftMale=false;ShowPage("character");},!draftMale);
            UiKit.Button(page,"MaleAppearance","侠客",370,554,144,44,()=>{draftMale=true;ShowPage("character");},draftMale);
            UiKit.Button(page,"CustomizeCharacter","容貌",40,554,144,44,OpenCustomization);
            UiKit.Button(page,"StyleGuofeng","古风仙子",534,554,144,44,()=>
            {
                State.Appearance.ModelStyle = State.Appearance.ModelStyle==1?0:1;
                if(State.Appearance.ModelStyle==1)draftMale=false;
                ShowPage("character");
            },State.Appearance.ModelStyle==1);
        }

        private void CreateCharacter()
        {
            string name=(nicknameDraft??"").Trim();
            if (!Regex.IsMatch(name,@"^[\p{IsCJKUnifiedIdeographs}a-zA-Z0-9]{2,10}$")) { Toast("昵称需要 2 至 10 个汉字、字母或数字"); return; }
            if (OnlineMode)
            {
                RunOnline(async () =>
                {
                    await Native.UpdatePerson(new UpdatePersonMessage { Name = name, Profession = draftCareer == 1 ? "DEFENSE" : draftCareer == 2 ? "AGILITY" : "ATTACK", Gender = draftMale ? "male" : "female", AppearanceJson = JsonUtility.ToJson(State.Appearance) });
                    await Native.RefreshGrowth();
                    ShowPage("home");
                }, "新的旅程开始了");
                return;
            }
            State.Nickname=name; State.Career=draftCareer; State.UseMaleModel=draftMale; Save(); ShowPage("home");
        }

        private void Home()
        {
            AdventureHud.Build(page,this);
        }
        public void OpenWorldMap()=>WorldMap();
        public void OpenSettings(){settingsReturn="home";ShowPage("settings");}
        public void PreviewAppearance(CharacterAppearance appearance)=>World.SetAppearance(appearance);
        public void OpenCustomization()
        {
            CloseDialog();appearanceReturn=CurrentPage;appearanceDraft=State.Appearance.Copy();appearanceEditing=true;appearanceTab=0;
            World.SetMode("character",CurrentPage=="character"?draftCareer:State.Career);World.SetPortraitCloseup(true);
            World.SetInputBlocked(true);Combat.SetRunning(false);page.gameObject.SetActive(false);BuildCustomization();
        }
        public void ApplyAppearancePreset(int index){appearanceDraft=CharacterAppearance.Preset(index);World.SetAppearance(appearanceDraft);BuildCustomization();}
        private void BuildCustomization()
        {
            if(modal){modal.gameObject.SetActive(false);Destroy(modal.gameObject);}
            modal=UiKit.Panel(stage,"CharacterCustomization",0,0,1280,720,Color.clear);modal.GetComponent<Image>().raycastTarget=true;
            CustomizationPage.Build(modal,this,appearanceDraft,appearanceTab,index=>{appearanceTab=index;BuildCustomization();},()=>{appearanceDraft=new CharacterAppearance();World.SetAppearance(appearanceDraft);BuildCustomization();},CloseDialog,()=>
            {
                var appearance = appearanceDraft.Copy();
                if (OnlineMode && CurrentPage != "character")
                {
                    RunOnline(async () => { await Native.UpdatePerson(new UpdatePersonMessage { Name = State.Nickname, AppearanceJson = JsonUtility.ToJson(appearance) }); CloseDialog(); }, "容貌已保存");
                    return;
                }
                State.Appearance=appearance;Save();CloseDialog();Toast("容貌已保存");
            });
        }

        public void OpenPhotoMode()
        {
            CloseDialog();World.SetMove(Vector2.zero);Combat.SetRunning(false);page.gameObject.SetActive(false);photoMode=true;
            modal=UiKit.Panel(stage,"PhotoMode",0,0,1280,720,Color.clear);modal.GetComponent<Image>().raycastTarget=true;
            modal.gameObject.AddComponent<WorldCameraGesture>().World=World;
            UiKit.IconButton(modal,"ClosePhoto","close","返回旅途",1190,28,CloseDialog);
            UiKit.IconButton(modal,"PhotoZoomIn","zoomIn","拉近",1190,104,()=>World.ZoomCamera(-1));
            UiKit.IconButton(modal,"PhotoZoomOut","zoomOut","拉远",1190,176,()=>World.ZoomCamera(1));
        }

        public void OpenMemories()
        {
            BuildMemoryAlbum(0);
        }

        private void WorldMap()
        {
            CloseDialog();
            World.SetMove(Vector2.zero);
            World.SetInputBlocked(true);Combat.SetRunning(false);
            modal=UiKit.Panel(stage,"WorldAtlas",0,0,1280,720,new Color32(255,247,230,255));
            modal.GetComponent<Image>().raycastTarget=true;
            UiKit.Label(modal,"万象诸界",48,26,650,62,36,UiKit.Ink);
            UiKit.Button(modal,"OpenChapters","章节主线",250,30,156,44,()=>ShowPage("chapters"),true);
            UiKit.Label(modal,World.RealmName,714,43,420,32,20,UiKit.Gold,TextAnchor.MiddleRight);
            UiKit.IconButton(modal,"CloseWorldAtlas","close","关闭",1176,29,CloseDialog);
            for(int i=0;i<PrototypeWorld.RealmNames.Length;i++)
            {
                int world=i;
                // Seven realms fit on a phone friendly atlas in a compact 3-row grid.
                float x=48+(i%3)*400, y=119+(i/3)*166;
                var tile=UiKit.Button(modal,"World"+i,"",x,y,384,150,
                    ()=> OpenRegionMap(world),World.RealmIndex==i);
                UiKit.Picture(tile.transform,"RealmView","Art/Realms/realm"+i,2,2,380,96);
                UiKit.Label(tile.transform,RealmMapCatalog.RegionNames[i],18,99,232,34,20,UiKit.Ink);
                UiKit.Label(tile.transform,RealmMapCatalog.Count(i)+" 处风景",246,102,120,30,18,UiKit.Muted,TextAnchor.MiddleRight);
                if(World.RealmIndex==i)UiKit.Label(tile.transform,"当前位置",220,14,144,30,18,UiKit.Gold,TextAnchor.MiddleRight);
                bool locked = OnlineMode
                    ? Native?.Snapshot != null && (Native.Snapshot.UnlockedRealmMask & (1 << i)) == 0
                    : Chapters != null && !Chapters.IsRealmUnlocked(i);
                if (locked)
                {
                    UiKit.Label(tile.transform,"尚未开启",220,14,144,30,18,UiKit.Muted,TextAnchor.MiddleRight);
                }
            }
        }

        public async void ClaimChapterFirstClear(int chapter)
        {
            if (OnlineMode) { await ClaimChapterFirstClearOnline(chapter); return; }
            ChapterDirector director = Chapters;
            if (director == null) return;
            if ((State.ChapterClearedMask & (1 << (chapter - 1))) != 0) { Toast("已领取"); return; }
            if (!director.TryClaimFirstClear(chapter)) { Toast("先开启本章最后一张图的宝箱"); return; }
            int coins = Rules.LootTable.ChapterFirstClear(chapter, 0);
            int essence = Rules.LootTable.ChapterFirstClear(chapter, 1);
            int experience = Rules.LootTable.ChapterFirstClear(chapter, 2);
            State.Coins += coins;
            State.Essence += essence;
            State.ChapterBadges++;
            Combat.AddExperience(experience);
            EquipItem reward = InventoryState.Create(UnityEngine.Random.Range(0, InventoryState.SlotCount), Rules.LootTable.ChapterFirstClear(chapter, 3));
            string equipmentNote;
            if (InventoryState.Add(State, reward)) equipmentNote = " · " + InventoryState.Name(reward);
            else { int salvage = InventoryState.SellValue(reward); State.Coins += salvage; equipmentNote = " · 背包已满，装备折算 " + salvage.ToString("N0") + " 银两"; }
            Save();
            // 先重刷页面再提示：ShowPage 会重建 Toast 节点。
            if (CurrentPage == "chapters") ShowPage("chapters");
            ScreenFx.SlowMo(.05f, .35f);
            ChapterClearBanner.Show(stage, chapter, new[]
            {
                "银两 +" + coins.ToString("N0"),
                "灵魄 +" + essence + "  ·  经验 +" + experience,
                "章节徽记 +1",
                equipmentNote.TrimStart(' ', '·')
            });
            Toast("首通 · " + ChapterCatalog.Get(chapter).name);
        }

        /// <summary>验证页用：只播放首通演出，不改动存档。</summary>
        public void ShowChapterClearBanner(int chapter)
        {
            ChapterClearBanner.Show(stage, chapter, new[]
            {
                "银两 +" + Rules.LootTable.ChapterFirstClear(chapter, 0).ToString("N0"),
                "灵魄 +" + Rules.LootTable.ChapterFirstClear(chapter, 1) + "  ·  经验 +" + Rules.LootTable.ChapterFirstClear(chapter, 2),
                "章节徽记 +1",
                "装备 · " + InventoryState.QualityName(Rules.LootTable.ChapterFirstClear(chapter, 3))
            });
        }

        private async System.Threading.Tasks.Task ClaimChapterFirstClearOnline(int chapter)
        {
            var client = Native;
            if (client == null || !client.Ready || !client.Connected) { Toast("连接正在恢复，请稍候"); return; }
            string message;
            try
            {
                var snapshot = await client.ClaimChapterFirstClear(chapter);
                message = string.IsNullOrEmpty(snapshot.Message) ? "章节状态已更新" : snapshot.Message;
            }
            catch (System.Exception exception) { message = exception.Message; }
            if (CurrentPage == "chapters") ShowPage("chapters");
            Toast(message);
        }

        public async void RefreshChapters()
        {
            var client = Native;
            if (client == null || !client.Ready || !client.Connected) { Toast("连接正在恢复，请稍候"); return; }
            try { await client.RefreshChapters(); }
            catch (System.Exception exception) { Toast(exception.Message); return; }
            if (CurrentPage == "chapters") ShowPage("chapters");
        }

        private bool talentSyncing;

        public async void RefreshTalent()
        {
            var client = Native;
            if (talentSyncing || client == null || !client.Ready || !client.Connected) return;
            talentSyncing = true;
            try { await client.RefreshTalent(); }
            catch (System.Exception exception) { Toast(exception.Message); }
            finally { talentSyncing = false; }
            if (CurrentPage == "talent" && client.Talent != null) ShowPage("talent");
        }

        public void LearnTalentOnline(string talentId)
        {
            var talent = TalentState.Find(Native != null && Native.Talent != null ? Native.Talent.Career : 0, talentId);
            RunTalentOnline(client => client.LearnTalent(talentId), state => talent != null && state.Accepted
                ? "「" + talent.name + "」升至 " + RankOf(state, talentId) + " 阶" : null);
        }

        public void ResetTalentOnline()
        {
            RunTalentOnline(client => client.ResetTalent(), state => state.Accepted ? "天赋已重置 · 灵魄 -" + state.ResetEssenceCost : null);
        }

        private async void RunTalentOnline(System.Func<NativeGameClient, System.Threading.Tasks.Task<NativeTalentState>> call,
            System.Func<NativeTalentState, string> success)
        {
            var client = Native;
            if (client == null || !client.Ready || !client.Connected) { Toast("连接正在恢复，请稍候"); return; }
            string message;
            try
            {
                var state = await call(client);
                message = string.IsNullOrEmpty(state.Message) ? success(state) : state.Message;
                if (string.IsNullOrEmpty(message)) message = "天赋状态已更新";
            }
            catch (System.Exception exception) { message = exception.Message; }
            if (CurrentPage == "talent") ShowPage("talent");
            Toast(message);
        }

        private static int RankOf(NativeTalentState state, string talentId)
        {
            foreach (NativeTalentRank rank in state.Ranks) if (rank.TalentId == talentId) return rank.Rank;
            return 0;
        }

        public void Rebirth()
        {
            if (OnlineMode) { Toast("联机轮回尚未开放"); return; }
            if (Chapters == null || !Chapters.TryRebirth()) { Toast("七章全部通关后方可轮回"); return; }
            World.SetRealm(0);
            Combat.Bind(World, State, Save, Toast);
            if (LifeSystem.Instance != null) LifeSystem.Instance.Rebind(State, Save, Toast);
            Save();
            ShowPage("chapters");
            Toast("轮回 · 第 " + State.NgLevel + " 周目 · 章节进度已重置");
        }

        private void AddWorldLabel(string text,Func<Vector3> position,Color color)
        {
            var label=UiKit.Label(page,text,0,0,150,32,20,color,TextAnchor.MiddleCenter);
            var anchor=label.gameObject.AddComponent<WorldLabelAnchor>();
            anchor.Position=position;anchor.Camera=World.WorldCamera;anchor.Parent=page;
        }

        private void Shell(string title)
        {
            UiKit.Panel(page,"HeaderShade",0,0,1280,104,new Color32(255,247,230,236));
            UiKit.IconButton(page,"Back","back","返回",32,26,()=>ShowPage(CurrentPage=="settings"?settingsReturn:"home"));
            UiKit.Label(page,title,110,27,360,56,32,UiKit.Ink);
            UiKit.Label(page,string.IsNullOrEmpty(State.Nickname)?"尚未启程":State.Nickname+"  "+State.Level+" 级",518,33,310,40,23,UiKit.Muted,TextAnchor.MiddleRight);
            UiKit.Label(page,"银两  "+State.Coins.ToString("N0"),862,33,342,40,24,UiKit.Gold,TextAnchor.MiddleRight);
            UiKit.Panel(page,"HeaderLine",32,103,1216,1,new Color32(176,138,90,150));
        }

        private void OfflineNotice(string title, string detail)
        {
            UiKit.Card(page,"OfflineNotice",340,236,600,216,new Color32(255,247,230,246));
            UiKit.Label(page,title,380,274,520,44,28,UiKit.Ink,TextAnchor.MiddleCenter);
            UiKit.Label(page,detail,380,326,520,34,20,UiKit.Muted,TextAnchor.MiddleCenter);
            UiKit.Button(page,"OfflineNoticeLogin","账号登录",490,376,300,46,OpenOnlineLogin,true);
        }

        private void Navigation()
        {
            UiKit.Panel(page,"NavigationShade",0,632,1280,88,new Color32(255,247,230,246));
            string[] ids={"home","mountains","equipment","pets","guild","community","titles"};
            string[] names={"小镇","宝山","装备","宝宝","盟会","同游","称号"};
            string[] icons={"home","mountain","sword","pet","guild","chat","star"};
            for(int i=0;i<ids.Length;i++)
            {
                string key=ids[i];
                var button=UiKit.Button(page,"Nav_"+key,"",220+i*140,643,130,60,()=>ShowPage(key),CurrentPage==key);
                var symbol=UiKit.Rect(button.transform,"Icon",18,16,28,28).gameObject.AddComponent<SymbolGraphic>();
                symbol.Symbol=icons[i];symbol.color=CurrentPage==key?Color.white:UiKit.Muted;symbol.raycastTarget=false;
                UiKit.Label(button.transform,names[i],56,0,78,60,23,CurrentPage==key?Color.white:UiKit.Ink);
                if (key == "community" && OnlineMode && Native != null && Native.TotalUnreadChatCount > 0)
                {
                    string unread = Native.TotalUnreadChatCount > 99 ? "99+" : Native.TotalUnreadChatCount.ToString();
                    var badge = UiKit.Panel(button.transform, "UnreadBadge", 102, 3, 26, 26, UiKit.Red);
                    UiKit.Label(badge, unread, 0, 0, 26, 26, 13, Color.white, TextAnchor.MiddleCenter);
                }
            }
            UiKit.Label(page,"轮回在线",32,645,192,34,25,UiKit.Gold);
            UiKit.Label(page,OnlineMode ? "七界同游" : "本地原型",32,679,192,22,17,UiKit.Muted);
            hintText=UiKit.Label(page,"",1090,652,164,42,19,UiKit.Muted,TextAnchor.MiddleCenter);
        }

        private void Guild()
        {
            UiKit.Label(page,State.GuildJoined?"碧空盟":"寻找同行者",54,148,610,60,42,UiKit.Ink);
            UiKit.Label(page,"盟友携手守护每一座山川",54,221,730,40,25,UiKit.Muted);
            UiKit.Panel(page,"GuildRule",54,290,1160,1,new Color32(176,138,90,180));
            UiKit.Label(page,"盟会荣誉",54,332,320,36,25,UiKit.Gold);
            UiKit.Label(page,State.GuildJoined?"盟会成员":"尚未加入",54,392,380,48,32,UiKit.Ink);
            UiKit.Label(page,"个人贡献",507,332,300,36,25,UiKit.Gold);
            UiKit.Label(page,State.Contribution.ToString(),507,392,300,48,36,UiKit.Ink);
            UiKit.Label(page,"驻地",916,332,280,36,25,UiKit.Gold);
            UiKit.Label(page,"隔世小镇",916,392,280,48,30,UiKit.Ink);
            UiKit.Button(page,"GuildAction",State.GuildJoined?"捐献 1,000 银两":"加入碧空盟",54,509,350,62,()=>
            {
                if(!State.GuildJoined) { State.GuildJoined=true; Save();ShowPage("guild");Toast("已加入本地盟会");return; }
                if(State.Coins<1000) { Toast("银两不足");return; }
                ShowDialog("盟会捐献","捐献 1,000 银两可获得 10 点贡献。",()=> { if(State.Coins<1000){Toast("银两不足");return;} State.Coins-=1000;State.Contribution+=10;Save();ShowPage("guild");Toast("捐献完成"); },"捐献");
            },true);
            UiKit.Label(page,"本地盟会 · 尚未连接其他玩家",450,519,720,44,23,UiKit.Muted);
        }

        private void Settings()
        {
            UiKit.Label(page,"画面与体验",54,143,570,52,34,UiKit.Ink);
            UiKit.Label(page,"帧率",54,233,240,48,25,UiKit.Ink);
            int fps=PlayerPrefs.GetInt(SavePrefix+"Fps",30);
            foreach(int value in new[]{30,60})
                UiKit.Button(page,"Fps"+value,value+" 帧",560+(value==30?0:210),229,190,56,()=> {PlayerPrefs.SetInt(SavePrefix+"Fps",value);PlayerPrefs.Save();ApplySettings();ShowPage("settings");},fps==value);
            UiKit.Label(page,"环境音量",54,326,320,48,25,UiKit.Ink);
            var track=UiKit.Panel(page,"VolumeSlider",566,334,394,40,new Color32(226,212,186,255));
            var fill=UiKit.Panel(track,"Fill",0,0,394,40,new Color32(152,206,160,255));
            var handle=UiKit.Panel(track,"Handle",0,0,26,48,UiKit.Gold);
            // 不把 fillRect 交给 Slider：它只改 anchor，而 UiKit.Rect 是绝对定位，宽度不会跟着变。
            var slider=track.gameObject.AddComponent<Slider>();slider.handleRect=handle;slider.targetGraphic=handle.GetComponent<Image>();
            track.GetComponent<Image>().raycastTarget=true;handle.GetComponent<Image>().raycastTarget=true;
            slider.onValueChanged.AddListener(value=> {fill.sizeDelta=new Vector2(394*value,40);PlayerPrefs.SetFloat(SavePrefix+"Volume",value);AudioListener.volume=value;});
            slider.value=PlayerPrefs.GetFloat(SavePrefix+"Volume",.45f);
            UiKit.Label(page,"登录区服："+GameServerSettings.Load().Name,54,398,490,42,23,UiKit.Muted);
            UiKit.Button(page,"ConfigureServers","区服设置",560,391,400,56,OpenServerSettings);
            UiKit.Button(page,"ReturnToLogin","返回登录",54,466,320,60,()=> {SaveNow();LeaveOnlineSession();DemoMode=false;State=Load(false);ShowPage("login");});
            UiKit.Button(page,"ResetDemo","重置试玩存档",410,466,338,60,()=>ShowDialog("重置试玩","清除 65 级试玩角色及进度。",()=> {PlayerPrefs.DeleteKey(SavePrefix+"demo");PlayerPrefs.Save();if(DemoMode){State=PrototypeState.Create(true);Combat.Bind(World,State,Save,Toast);ShowPage("settings");}Toast("试玩存档已重置");},"重置"));
            UiKit.Label(page,"轮回在线 · " + Application.version + " · " + ConnectionCaption,54,562,1050,32,22,UiKit.Muted);
            if (OnlineMode) UiKit.Button(page,"AccountProfile","账号角色",796,466,320,60,OpenOnlineProfile);
        }

        public void ShowDialog(string title,string body,Action confirm=null,string confirmLabel="确定")
        {
            CloseDialog();World.SetMove(Vector2.zero);
            World.SetInputBlocked(true);Combat.SetRunning(false);
            modal=UiKit.Panel(stage,"Modal",0,0,1280,720,new Color(.2f,.14f,.08f,.58f));
            modal.GetComponent<Image>().raycastTarget=true;
            UiKit.Card(modal,"DialogBody",342,166,596,386,new Color32(255,247,230,252));
            UiKit.Panel(modal,"DialogRule",342,166,596,3,UiKit.Gold);
            UiKit.Label(modal,title,382,197,472,56,32,UiKit.Ink);
            UiKit.IconButton(modal,"CloseDialog","close","关闭",864,188,CloseDialog);
            UiKit.Label(modal,body,382,270,508,168,24,UiKit.Muted,TextAnchor.UpperLeft);
            if(!string.IsNullOrEmpty(confirmLabel))
            {
                if(confirm!=null)UiKit.Button(modal,"CancelDialog","取消",382,470,174,56,CloseDialog);
                UiKit.Button(modal,"ConfirmDialog",confirmLabel,confirm==null?382:580,470,confirm==null?508:310,56,()=> { CloseDialog();confirm?.Invoke(); },true);
            }
        }

        public void CloseDialog()
        {
            UnwatchLife();
            CloseOnlineDialog();
            CloseServerSettings();
            if(modal){modal.gameObject.SetActive(false);Destroy(modal.gameObject);modal=null;}
            if (LifeSystem.Instance != null) LifeSystem.Instance.CloseFishing();
            if(appearanceEditing)
            {
                appearanceEditing=false;World.SetPortraitCloseup(false);World.SetAppearance(State.Appearance);page.gameObject.SetActive(true);
                World.SetMode(appearanceReturn,appearanceReturn=="character"?draftCareer:State.Career);
            }
            if(photoMode&&page){page.gameObject.SetActive(true);photoMode=false;}
            World?.SetInputBlocked(false);Combat?.SetRunning(CurrentPage=="home");
        }
        public void Toast(string message) { if(!toastRoot)return; toastText.text=message;toastUntil=Time.unscaledTime+2.6f;toastRoot.SetAsLastSibling();toastRoot.gameObject.SetActive(true); }
        public void Hint(string message) { if(hintText)hintText.text=message; }
        public void Save() { if(State==null||SuppressPersistence||OnlineMode)return;saveThrottle.MarkDirty(); }
        /// <summary>把已穿戴装备映射到主角身上的常驻光效；数值变化才重建，模型换装不重建。</summary>
        private void TickEquipmentAura()
        {
            if(World==null||State==null)return;
            int quality=0,enhance=0;
            if(OnlineMode)quality=State.EquipmentQuality;
            else if(State.Inventory!=null)
                foreach(EquipItem item in State.Inventory)
                    if(item.Equipped){quality=Mathf.Max(quality,item.Quality);enhance+=item.Enhance;}
            if(quality==auraQuality&&enhance==auraEnhance)return;
            auraQuality=quality;auraEnhance=enhance;
            World.SetEquipmentAura(quality,enhance);
        }
        /// <summary>穿戴/卸下后闪一次品质光柱。</summary>
        public void FlashEquipmentAura() { TickEquipmentAura();World?.FlashEquipmentAura(Mathf.Max(auraQuality,0)); }
        /// <summary>立即落盘：切换存档对象或退出前必须用这个，否则节流窗口里的改动会随旧对象一起丢失。</summary>
        public void SaveNow() { if(State==null||SuppressPersistence||OnlineMode)return;saveThrottle.MarkDirty();saveThrottle.Flush(); }
        private void WriteSave() { State.Sanitize();PlayerPrefs.SetString(CurrentSaveKey,JsonUtility.ToJson(State));PlayerPrefs.Save(); }
        private PrototypeState Load(bool demo)
        {
            try
            {
                string json=PlayerPrefs.GetString(SavePrefix+(demo?"demo":"new"),"");
                var state=string.IsNullOrEmpty(json)?PrototypeState.Create(demo):JsonUtility.FromJson<PrototypeState>(json);
                state.Sanitize();
                // 试玩号必须能进入全部地图，旧试玩存档迁移后同样保持全通。
                if(demo)state.ChapterClearedMask=0x7f;
                return state;
            }
            catch(Exception) { return PrototypeState.Create(demo); }
        }
        private void ApplySettings() { QualitySettings.vSyncCount=0;Application.targetFrameRate=PlayerPrefs.GetInt(SavePrefix+"Fps",30);AudioListener.volume=PlayerPrefs.GetFloat(SavePrefix+"Volume",.45f); }
        private void Update()
        {
            Network?.Tick();
            saveThrottle.Tick(Time.unscaledDeltaTime);
            TickEquipmentAura();
            if(GuideDirector.Refresh(State,Toast))Save();
            if(lastSafe!=Screen.safeArea||lastScreen!=new Vector2(Screen.width,Screen.height))FitScreen();
            if(toastRoot&&Time.unscaledTime>toastUntil)toastRoot.gameObject.SetActive(false);
            if(Input.GetKeyDown(KeyCode.Escape)){if(modal)CloseDialog();else ShowPage(CurrentPage=="login"?"login":CurrentPage=="character"?"login":"home");}
        }
        private void OnApplicationPause(bool paused) { if(paused){World?.SetMove(Vector2.zero);SaveNow();} (Network as IoGameNetworkSession)?.SetSuspended(paused); }
        private void OnApplicationFocus(bool focus) { if(!focus)World?.SetMove(Vector2.zero); }
        private void OnApplicationQuit() => SaveNow();
        private void OnDestroy() { Network?.Disconnect(); }
    }

    public sealed class CharacterOrbit : MonoBehaviour,IDragHandler
    {
        public PrototypeWorld World;
        public void OnDrag(PointerEventData data) { World.RotateHero(-data.delta.x*.35f); }
    }

    public sealed class WorldLabelAnchor : MonoBehaviour
    {
        public Func<Vector3> Position;
        public Camera Camera;
        public RectTransform Parent;
        private Text label;
        private RectTransform rect;
        private void Awake(){label=GetComponent<Text>();rect=(RectTransform)transform;}
        private void LateUpdate()
        {
            if(label==null||Camera==null||Position==null||Parent==null)return;
            Vector3 screen=Camera.WorldToScreenPoint(Position());
            label.enabled=screen.z>0;
            if(!label.enabled)return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Parent,screen,null,out Vector2 point);
            rect.anchoredPosition=new Vector2(point.x-75,point.y+16);
        }
    }

    public sealed class MobileJoystick : MonoBehaviour,IPointerDownHandler,IDragHandler,IPointerUpHandler
    {
        public PrototypeWorld World;
        public RectTransform Thumb;
        private int pointer=int.MinValue;
        public void OnPointerDown(PointerEventData data){if(pointer!=int.MinValue)return;pointer=data.pointerId;OnDrag(data);}
        public void OnDrag(PointerEventData data)
        {
            if(pointer!=data.pointerId)return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,data.position,data.pressEventCamera,out Vector2 local);
            Vector2 delta=Vector2.ClampMagnitude(local-new Vector2(82,-82),54);
            Thumb.anchoredPosition=new Vector2(54,-54)+delta;
            World.SetMove(delta/54);
        }
        public void OnPointerUp(PointerEventData data){if(pointer==data.pointerId)ResetInput();}
        private void ResetInput(){pointer=int.MinValue;if(Thumb)Thumb.anchoredPosition=new Vector2(54,-54);if(World)World.SetMove(Vector2.zero);}
        private void OnDisable()=>ResetInput();
        private void OnApplicationPause(bool pause){if(pause)ResetInput();}
        private void OnApplicationFocus(bool focus){if(!focus)ResetInput();}
    }

    public sealed class PageFadeIn : MonoBehaviour
    {
        private CanvasGroup group;
        private RectTransform rect;
        private Vector2 basePosition;
        private float startedAt;
        private static readonly float Duration = .18f;

        public void Restart()
        {
            if (!group) group = GetComponent<CanvasGroup>();
            if (!group) group = gameObject.AddComponent<CanvasGroup>();
            if (!rect) rect = (RectTransform)transform;
            basePosition = rect.anchoredPosition;
            rect.anchoredPosition = basePosition + new Vector2(0f, -16f);
            group.alpha = 0f;
            startedAt = Time.unscaledTime;
            enabled = true;
        }

        private void Update()
        {
            if (!group) { enabled = false; return; }
            float t = Mathf.Clamp01((Time.unscaledTime - startedAt) / Duration);
            group.alpha = t * t * (3f - 2f * t);
            if (rect) rect.anchoredPosition = Vector2.Lerp(basePosition + new Vector2(0f, -16f), basePosition, t);
            if (t >= 1f) enabled = false;
        }
    }
}




