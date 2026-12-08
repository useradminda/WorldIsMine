using UnityEngine;
using System.Collections.Generic;


public class UnitLogicBase
{
    private Nebukam.ORCA.Agent agenter;
    public Nebukam.ORCA.Agent Agenter => agenter;

    private UnitProp prop;
    public UnitProp Prop => prop;

    private BattlePlayer ownerPlayer;
    /// <summary>闁荤喐绮庢晶妤呭箰閸涘﹥娅犻柣妯款嚙绾偓闂佸搫娲﹀銊х矓閹绢喗鐓欑痪鐗埫禍楣冩煟韫囨洖浠ч柛瀣枔閺侇噣鎼归崗澶婁壕缁绢厼鎷嬮崯鍥╃磼鏉堛劎绠炵€规洩绻濆鏉戭潩鏉堚敩銏ゆ倵閻㈢浜板ù婊呭仱閻涱噣宕卞Ο铏圭獮閻庡箍鍎卞ú锕傚汲韫囨稒鐓涢柛鎰ㄦ櫆閺嬪嫮绱掗崣妯哄祮闁哄苯鑻濂稿幢濡厧甯庣紓鍌氬€烽悞锕傚垂閻㈠憡鍋╁Δ锝呭暙杩?/summary>
    public BattlePlayer OwnerPlayer => ownerPlayer;
    /// <summary>闁荤喐绮庢晶妤呭箰閸涘﹥娅犻柣妯款嚙绾偓闂佸搫娲﹀銊х矓閹绢喗鐓欑痪鐗埫禍楣冩煟韫囨洖浠ч柛瀣枔閺侇噣鎼归崗澶婁壕闁荤喐婢橀。铏箾閸喎鐏╃紒顔碱煼閸┾偓妞ゆ帒瀚粈鍐╃箾閸℃ê淇柛鐔风箻濮婂宕掗妶鍛亪闂佹椿鍋呴敃銏ょ嵁閳ь剛鎲哥€ｎ喖鐒?/summary>
    public BattlePlayer Player => ownerPlayer;
    /// <summary>闂備胶鍘ч…閿嬬鐠鸿　鏋栭柣鏃傚帶缁狅綁鏌″畵顔肩Ф缁€鍫ユ⒑缁嬭法绠ｇ紒鎻掝煼椤㈡碍瀵奸弶鎴犵厬闂佸搫绋侀崑鍛存偩闁秵鍊甸柣鐔哄濠€浼存煛閸☆厾绉柟顔藉▕閸┾剝绗熼崶褎娅冨┑鐑囩到濞茬娀宕滃┑鍥ь嚤闁告稑鐡ㄩ弲顒勬倶閻愯埖顥夐柣锕€鐖奸弻?UID闂備線娼уΛ鏃傜矆娓氣偓楠炲啴寮撮悩鐢电厠闂佺厧澹婇崗姗€宕戦幘瀛樺闁硅偐鍋樼划鎾绘⒑缁嬭法孝缂佽鐗撻崺鈧い鎴炲缁佷即鏌涙惔娑樺闁诡喗鐟╅幃鐑芥偋閸繍浼呴梻鍌氬€搁崯浼村窗鎼淬劍鍤嬪ù鍏兼綑杩?/summary>
    public BattlePlayer PlayerInfo => ownerPlayer;

    /// <summary>闂傚倷鐒﹁ぐ鍐矓閻㈢钃熷┑鐘插婵ジ鏌涢幘妤€鎳忛悗顓㈡⒑閸涘娈曟繛鍙夊灩缁辩偤宕ㄩ弶鎴狀吋闂侀€炲苯澧板ù鐙呯畵閹瑩妫冨☉婊咁槹闂佽娴烽、濠囶敊閹邦喗顫曟繝闈涱儐閻掑鏌涚仦鍓х煁闁哄棗绻愰湁婵犲﹤鍟幑锝咁熆鐟欏嫬绗掗柍缁樻尰缁绘繈宕掑顒傛闂備礁鎽滈崑鎴﹀磹閺嶎厼鍨傞柕濞炬櫆閸ゆ劙姊洪鈧粔鐢靛枈閸岀偞鈷戦柟缁樺笧鑲栭梺杞扮劍閹瑰洤顕ｉ鐐磯闁告繂瀚埀顒€銈搁弻鐔肩嵁閸喚浠肩紓鍌氱Т閿曪附绂掗敃鍌涘€锋い蹇庣娴?/summary>
    public void SetOwnerPlayer(BattlePlayer player)
    {
        ownerPlayer = player;
    }

    /// <summary>
    /// 婵犵數鍋為幐鎼佸箠閹版澘绠栧┑鐘叉搐绾偓闂佸搫娲﹀銊х矓閹绢喗鐓曢柨鏂挎惈婵¤姤绻濋埀顒佸閺夋垶宓嶉梺缁樺灦閿氶柣蹇旂洴閺岋繝宕掑☉鏍︽勃闂佺厧鐏氶崹鍧楀箚閸愵喖绀嬫い鎾跺€敃鍌涚厵妞ゆ垵娼″鐑芥煃瑜滈崗娑氱博缁穪f闂備線娼уΛ鏃堟倿閿曞倸绠栫€规洖娲﹂～鏇㈡煏韫囧鐏紒鎰殜閺屸€愁吋閸涱喗鎮欓梺纭呮腹閸楁娊骞冮幎钘夌厸濞撴艾娲ら弲娆撴偡濠婂懎顣奸悽顖涘浮閹牆顫滈埀顒佷繆?    /// </summary>
    public void ClearBattleRuntime()
    {
        stateMachine?.ExitState();
        buffLogicMachine?.Die();
        prop?.SetMaxHp(0, false);
        heroLevel = 1;
        heroExperience = 0;
        heroKillCount = 0;
        for (int i = 0; i < skillList.Count; i++)
        {
            skillList[i]?.ClearBattleRuntime();
        }
        searchTarget = null;
        searchTargetUId = -1;
        ownerPlayer = null;
        soldierHudGroupId = 0;
        UnitView = null;
        recycleIdQueued = false;
        crossedBattleCenter = false;
        externalPullDirection = Vector3.zero;
        externalPullMultiplier = 0f;
        externalPullRemainTime = 0f;
    }

    private Vector3 moveForward;

    public bool DirtyForward = true;

    private UnitLogicBase searchTarget;
    private int searchTargetUId;

    private Vector3 catchForward;
    public Vector3 TargetForward
    {
        get
        {
            Vector3 finalForward;
            if (searchTarget != null && searchTarget.IsDead == false && searchTarget.UId == searchTargetUId)
            {
                finalForward = Vector3.Normalize(searchTarget.GetClosestPoint(CurPos) - CurPos);
            }
            else
            {
                finalForward = moveForward;
            }
            if (catchForward != finalForward)
            {
                DirtyForward = true;
                catchForward = finalForward;
            }
            return finalForward;
        }
    }

    private ECampType campType;
    public ECampType CampType => campType;

    private int campTypeInt;
    public int CampTypeInt => campTypeInt;

    private int otherCampTypeInt = -1;
    public int OtherCampTypeInt => otherCampTypeInt;

    private SoliderCfg soliderCfg;
    public SoliderCfg SoliderCfg => soliderCfg;

    private SkillLogicBase normalSkill;
    public SkillLogicBase NormalSkill => normalSkill;

    private List<SkillLogicBase> skillList = new List<SkillLogicBase>();

    public List<SkillLogicBase> SkillList => skillList;

    private StateMachine stateMachine;
    public StateMachine StateMachine => stateMachine;

    private BuffLogicMachine buffLogicMachine = new BuffLogicMachine();
    public BuffLogicMachine BuffLogicMachine => buffLogicMachine;

    public UnitView UnitView;

    public Vector3 CurPos
    {
        get
        {
            if(UnitType == EUnitType.Wall)
            {
                return UnitManager.Instance.GetWallCenter(CampType);
            }
            return Agenter.pos;
        }
    }

    public bool IsDead => Prop.Hp <= 0;

    public UnitLogicBase SearchTarget => searchTarget != null && searchTarget.IsDead == false && searchTarget.UId == searchTargetUId ? searchTarget : null;

    /// <summary>获取当前锁定的原始目标，供已经进入攻击动作的投石技能读取目标位置快照。</summary>
    public UnitLogicBase RawSearchTarget => searchTarget != null && searchTarget.UId == searchTargetUId ? searchTarget : null;

    private int uid;
    public int UId => uid;

    private int index;
    public int Index => index;

    private int attackBuffValue;
    private bool recycleIdQueued;
    private bool crossedBattleCenter;
    private bool isReinforcement;
    private long soldierHudGroupId;
    private Vector3 externalPullDirection;
    private float externalPullMultiplier;
    private float externalPullRemainTime;
    public bool IsReinforcement => isReinforcement;
    public bool HasCrossedBattleCenter => crossedBattleCenter;
    public long SoldierHudGroupId => soldierHudGroupId;

    private float logicRatio = 1;

    /// <summary>闂佺厧顭锋禍璺衡枖閻旀眹浜归柟鎯у暱椤ゅ懐绱掑☉姗嗘Ш濡ょ姴娲弫宥囦沪閻愵剛褰梻渚囧亝閼归箖鏁嶇€ｎ喖绀傞柛蹇撴憸閻熸繂霉閿濆牊纭堕柡浣靛€楅幏鐘诲Ψ閵壯勬喕濠电偛鐗忛崑锝夊焵?/summary>
    private int heroLevel = 1;

    /// <summary>英雄当前等级内已累计的击杀经验。</summary>
    private int heroExperience;

    /// <summary>英雄本场战斗的击杀数量，升级提示读取该值。</summary>
    private int heroKillCount;

    /// <summary>闂佺厧顭锋禍璺衡枖閻旂厧纭€闁搞儮鏅犻悰鎾绘煙绾版ê浜鹃梻鍌氭礌閸嬫捇鏌ｉ妸銉ヮ仼婵炲瓨鍔楅埀顒冾潐閼归箖宕甸鈧鍫曞焵椤掑倻纾奸煫鍥ㄧ〒瀹曪綁鏌?/summary>
    private const int HeroExperiencePerLevel = 100;

    /// <summary>闂佺厧顭锋禍璺衡枖閻旂厧绀傚ù锝囩摂閸熷懘寮堕崼鐔峰姢闁糕晛鐭傞幆鍐礋椤掍椒绮俊銈呭€归…鍥偤閹寸姷妫憸瀣焵?/summary>
    private const int HeroMaxLevel = 100;

    /// <summary>闂佺厧顭锋禍璺衡枖閻旂厧纭€闁搞儮鏅犻悰鎾绘煟濡ゅ嫷娼愰柡鍛劦閹啴宕熼婊冪闁荤姳闄嶉崐鏍箰闁秴缁╅柣鎰靛墯椤ρ囨⒒閳ь剛鎲楅妶鍌氫壕?/summary>
    private const float HeroLevelUpEffectDuration = 2f;

    /// <summary>闂佺厧顭锋禍璺衡枖閻旀眹浜归柟鎯у暱椤ゅ懐绱掑☉姗嗘Ш濡ょ姴娲俊?/summary>
    public int HeroLevel => heroLevel;

    /// <summary>英雄当前等级内已累计的击杀经验。</summary>
    public int HeroExperience => heroExperience;

    /// <summary>英雄本场战斗的击杀数量。</summary>
    public int HeroKillCount => heroKillCount;

    /// <summary>闂佺厧顭锋禍璺衡枖閻旀哺鎺曠疀閺囥垻宕滈梺鍛婎殔濞层劍顨ラ崶顒€绠ラ柍褜鍓熷Λ渚€鍩€椤掑嫭鍎嶉柛鏇ㄥ幘閻ュ懎螖閻樿尪顫﹂柍?/summary>
    public int HeroMaxExperience => HeroExperiencePerLevel;

    /// <summary>闂佺厧顭锋禍璺衡枖閻旀眹浜归柟鎯у暱椤ゅ懐绱掑☉姗嗘Ш濡ょ姴娲ㄩ埀顒傛暩閹虫挾鑺遍弻銉﹀剭闁告洦鍓氭禒妯侯熆閸棗鎳忛弲鎼佹煕濞戞粍顥夐柍褜鍓涢鏇㈠焵?/summary>
    public int HeroMaxHp => Prop != null ? Prop.MaxHp : 0;

    public float LogicRatio
    {
        get
        {
            if (logicRatio <= 0f)
                return 0f;
            return logicRatio;
        }
    }

    private EUnitType eUnitType = EUnitType.Solider;
    public EUnitType UnitType => eUnitType;

    public UnitLogicBase(int cfgId, int uid, ECampType campType, Vector3 moveForward, int index, bool isReinforcement = false, BattlePlayer ownerPlayer = null)
    {
        this.index = index;
        this.uid = uid;
       
        this.campType = campType;
        this.campTypeInt = (int)campType;
        this.otherCampTypeInt = campType == ECampType.Blue ? (int)ECampType.Red : (int)ECampType.Blue;
        this.moveForward = Vector3.Normalize(moveForward);
        this.isReinforcement = isReinforcement;
        soldierHudGroupId = 0;
        // 闂傚倷鐒﹁ぐ鍐矓閸洖鏋侀柟鎹愵嚙缁狅綁鏌″畵顔煎閸撶兘姊虹紒妯肩煠闁搞劋鍗宠棟闁哄被鍎查崑銊╂煏婵犲繐顩慨濠囩畺閺岋繝宕煎┑鎰ョ紓浣稿船閻栫厧鐣峰Δ鍛ㄩ柨鏃傛櫕閸樻劙姊虹紒妯侯棜闁哄懏鐩、娆忣吋婢跺﹦鐫勯柣鐘辩濠€杈╃矆婢跺搴ㄥ炊閵娧呯暭闂佸搫妫岄崑鎾绘⒑閸涘鐒介柛鐘叉唉閵囨劙顢曢敃鈧懜褰掓煏閸繄澧愰柛瀣崌瀹曨亪宕橀鍕偓鎸庝繆椤愵剛绋婚柣妤侇殜椤㈡洘绺界粙璺槴濠电偞鍨堕…鍥╂閿曞倹鐓欓梻鍫熺〒灏忔繝鐢靛仜濞差參骞冩禒瀣╅柍鍝勫€甸弸鍛存⒑鐟欙絽浜鹃梺闈涱槴閺呮繄鏁☉銏″仯濞达綁娼ч埀顒侇殘閺侇噣鎼归崗澶婁壕缁绢厼鎳愰崼顏堟煃?        
        this.ownerPlayer = ownerPlayer ?? BattlePlayerManager.Instance.GetCampPlayer(campType);
        soliderCfg = SoliderCfgConfig.Ins.SearchById(cfgId);
        initProp();
        initSkills();
    }

    // 闂備焦鎮堕崕鎶藉磻閻愬搫鏋侀悷娆忓婵挳鎮归幁鎺戝闁?
    public void CycleUse(int cfgId, int uid, Vector3 moveForward, bool isReinforcement = false, BattlePlayer ownerPlayer = null)
    {
        UnitView = null;
        buffLogicMachine.Die();
        soldierHudGroupId = 0;
        recycleIdQueued = false;
        crossedBattleCenter = false;
        this.uid = uid;
        this.moveForward = Vector3.Normalize(moveForward);
        searchTarget = null;
        searchTargetUId = -1;
        catchForward = Vector3.zero;
        DirtyForward = true;
        this.isReinforcement = isReinforcement;
        this.ownerPlayer = ownerPlayer ?? this.ownerPlayer ?? BattlePlayerManager.Instance.GetCampPlayer(campType);
        soliderCfg = SoliderCfgConfig.Ins.SearchById(cfgId);
        logicRatio = 1f;
        attackBuffValue = 0;
        externalPullDirection = Vector3.zero;
        externalPullMultiplier = 0f;
        externalPullRemainTime = 0f;
        initProp();
        initSkills();
    }

    public void InitStateMachine()
    {
        stateMachine = new StateMachine(this);
    }

    // 缂傚倸鍊烽悞锕傚垂閻㈠憡鍋╅柣鎰靛墰閳绘棃鏌嶈閸撴氨绮欐径鎰仏婵帞鈧钞t
    public void BindAgent(Nebukam.ORCA.Agent agenter)
    {
        this.agenter = agenter;
    }

    // 缂傚倸鍊烽悞锕傚垂瀹曞洨鍗氶悗娑欘焽閳绘梹銇勮箛鎾村偍闁逞屽墮閸熸挳骞?
    public void BindUnitView(UnitView unitView)
    {
        this.UnitView = unitView;
        if (SoliderCfg != null && SoliderCfg.atkAnimTime > 0f)
        {
            UnitView.ActionFlowComponent.SetActionAnimationLength(EActionType.attack, SoliderCfg.atkAnimTime);
        }
        UnitView.RefreshRankEffects(this);
        if (UnitFactory.IsHero(SoliderCfg.id))
        {
            GlobalEventManager.Instance?.RegisterHero(this);
        }
    }

    public void RecycleAfterDeathView()
    {
        ClearExternalPull();
        if (recycleIdQueued)
        {
            return;
        }
        if (UnitFactory.IsHero(SoliderCfg.id))
        {
            if (!IsDead)
            {
                return;
            }
            BattleHUDPanel.Instance?.RemoveHeroHud(this);
            // 英雄 View 已进入回收流程，解除逻辑对象对旧 View 的引用，避免重生时继续操作旧位置缓存。
            UnitView = null;
            GlobalEventManager.Instance?.UnregisterHero(this);
            BattleHeroReviveManager.Instance?.ScheduleRevive(this);
            return;
        }
        else if (soldierHudGroupId > 0)
        {
            BattleHUDPanel.Instance?.RemoveSoldierFromGroup(soldierHudGroupId, this);
            soldierHudGroupId = 0;
        }
        recycleIdQueued = true;
        UnitFactory.RecycleId(CampType, Index, UnitFactory.IsHero(SoliderCfg.id), IsReinforcement);
    }

    /// <summary>濠电偞鍨堕幑鍥╃磽濮樻墎鍋撳顓炩枙婵﹤娼″畷鐔碱敍濮橆収浠ч梻浣圭湽閸ㄥ宕伴幇顓狀浄妞ゆ棁妫勭欢鐐碘偓骞垮劚閻楁粓寮ㄩ妸鈺傗拺闁圭粯甯炵粻鐐烘煃瑜滈崗娑氱博缁穪f闂備線娼уΛ鏃堟倿閿旀垝绻嗙憸鏃堝箠濡ゅ懏瀵犲璺猴攻閻庡姊洪崨濠庢畷婵炲吋鐟╅獮蹇斿鐎涙ê浜归梺鐓庢憸椤ｄ粙宕戦幘瀛樺閻熸瑥瀚惃濠氭⒑閹稿海鈽夊┑鍌涙⒒瀵板﹪鎮欓鍌楁敵濠电娀娼ч悧濠傗枔瀹€鍕厱婵☆垳鍘ч弸鏃堟煕鐏炶濡兼い鏇秮瀵潙螣瀹勯澹曟繛鎴炴煣濞寸摵闂備礁鎲＄划宀勬儔閼测晜鏆滈柧蹇撳帨閸嬫挾娑甸崨顔俱€愮紓鍌氱Т閿曪附绂掗敃鍌涘€锋い蹇庣娴?/summary>
    /// <summary>闁荤姳鐒﹀妯肩礊瀹ュ鍤愰梺顒€绉电喊鍌炴煕閹寸姷甯涙繛鐓庡暟缁辨帟绠涘☉姘煑闂佹寧绋戦惌渚€骞撻鍫濈濞寸厧鐡ㄩ～宀勬煕婵犲倸鎮戞俊鐐插€块獮鎾诲箛椤掆偓绾惧磭绱掑☉姗嗘Ш濡ょ姴娲悰顕€鎳滈崹顐㈠晩闂佽　鍋撻柟顖嗗啰锛撶紓浣哄珡閸涱収妫楅梺杞扮閻楀嫰鍩€?/summary>
    public void AddHeroKillExperience()
    {
        if (SoliderCfg == null || !UnitFactory.IsHero(SoliderCfg.id) || IsDead)
        {
            return;
        }

        heroKillCount++;
        if (heroLevel >= HeroMaxLevel)
        {
            // 满级英雄经验条保持满格，后续击杀经验直接忽略。
            heroExperience = HeroExperiencePerLevel;
            BattleHUDPanel.Instance?.SetHeroExperience(this, HeroMaxLevel, heroExperience, HeroExperiencePerLevel, 1);
            return;
        }

        heroExperience++;
        bool leveledUp = false;
        while (heroExperience >= HeroExperiencePerLevel && heroLevel < HeroMaxLevel)
        {
            heroExperience -= HeroExperiencePerLevel;
            heroLevel++;
            leveledUp = true;
        }

        if (heroLevel >= HeroMaxLevel)
        {
            // 达到等级上限后保留满经验值，让 HUD 经验条保持满格。
            heroExperience = HeroExperiencePerLevel;
        }

        if (leveledUp)
        {
            int levelHp = SoliderCfg.hp + Mathf.Max(0, SoliderCfg.hpByLvl) * (heroLevel - 1);
            Prop.SetMaxHp(levelHp, false);
            if (UnitView != null && !string.IsNullOrWhiteSpace(SoliderCfg.lvUpEffect))
            {
                UnitView.PlayHeroLevelUpEffect(SoliderCfg.lvUpEffect, HeroLevelUpEffectDuration);
            }

            BattlePanel.Instance?.EnqueueHeroLevelUp(CampType, SoliderCfg.id, PlayerInfo, heroLevel, heroKillCount);
        }

        BattleHUDPanel.Instance?.SetHeroExperience(this, heroLevel, heroExperience, HeroExperiencePerLevel, 1);
        BattleHUDPanel.Instance?.RefreshHeroHp(this);
    }

    /// <summary>闂佸湱顭堥ˇ閬嶅矗鎼淬劍鍤愰梺顒€绉电喊鍌滄喐閻楀牊灏褏濮风划鍨緞瀹€鍕礈闂備焦褰冪粔鐢稿蓟婵犲嫭濯奸柨娑樺閺嗩剟鏌￠崼姘壕婵犮垹鐖㈤崨顔芥闂佸憡绋栧Λ鍕焵椤掑倶鈧妲愬┑鍥х窞鐎广儱妫欓妵鐔兼煛閸愵厼鐓愬ù鐙€鍠楀鍕吋閸涱垳歇闂佸憡鎸哥粔鍫曞极閹捐宸濋柦妯侯槴閸嬫挾绮悰鈥充壕?/summary>
    public void RefreshHeroMaxHpForLevel(bool restoreCurrentHp)
    {
        if (SoliderCfg == null || !UnitFactory.IsHero(SoliderCfg.id))
        {
            return;
        }

        int levelHp = SoliderCfg.hp + Mathf.Max(0, SoliderCfg.hpByLvl) * (heroLevel - 1);
        Prop.SetMaxHp(levelHp, restoreCurrentHp);
    }
    public void PrepareForRevive()
    {
        RefreshHeroMaxHpForLevel(true);
        BuffLogicMachine.Die();
        SetSearchTarget(null);
        logicRatio = 1f;
        DirtyForward = true;
        crossedBattleCenter = false;
        externalPullDirection = Vector3.zero;
        externalPullMultiplier = 0f;
        externalPullRemainTime = 0f;
        for (int i = 0; i < skillList.Count; i++) skillList[i]?.ClearBattleRuntime();
        InitStateMachine();
    }

    /// <summary>
    /// 闂佽崵濮抽悞锕€顭垮Ο鑲╃鐎广儱娲︾€氭岸鏌曟径鍫濆姷缂佽鲸绮撻弻娑滅疀閹炬湹绮垫繝鈷€鍐ゅù鐙呯畵閹瑩宕归銈嗘闂備胶绮竟鏇㈠疾濞戙埄鏁婄€广儱顦惌妤併亜閹哄棗浜鹃梺杞扮劍缁海妲?HUD 缂傚倸鍊搁崐褰掓偋閺嚶颁汗闁秆勵殔杩?    /// </summary>
    public void SetSoldierHudGroupId(long groupId)
    {
        soldierHudGroupId = groupId;
    }

    public void UnitUpdate(float dt)
    {
        if (UnitType == EUnitType.Solider)
        {
            if (Agenter == null)
            {
                Debug.LogError("UnitLogicBase Agent missing.");
                return;
            }
            if (stateMachine != null)
            {
                stateMachine.UpdateState(dt);
            }
            ApplyExternalPull(dt);
            if (buffLogicMachine != null)
            {
                buffLogicMachine.UpdateBuffMachine(dt);
            }
            if (skillList.Count > 0)
            {
                for(int i = 0; i < skillList.Count; i++)
                {
                    skillList[i].SkillUpdate(dt);
                }
            }

            BattleCenterStoneController.Instance?.CheckUnitCrossing(this);
        }
    }

    public void MarkCrossedBattleCenter()
    {
        crossedBattleCenter = true;
    }

    public void UnitLateUpdate(float dt)
    {
        if (UnitType == EUnitType.Solider && stateMachine != null)
        {
            stateMachine.LateUpdateState(dt);
            ClampAgentInsideRvoBorder();
            ClampAgentOutsideEnemyWall();
        }
    }

    /// <summary>
    /// 闂備線娼婚懙瑙勬櫠缁插硡闂佽娴烽幊鎾诲嫉椤掑嫬鍨傛慨妯挎硾鐎氬銇勯幒鍡椾壕闂佺鍩栧銊╁箯鐎ｎ喗鏅柛鏇ㄥ幗濮ｅ牓姊洪崨濠呭閻庢稈鏅犻幃褎鎯旈埥鍡樻〃闂佹寧绻傞悧蹇旑殭闂佸搫顦弲娑樏洪埡鍐崥闁绘柨鍚嬮崑鈺冣偓鍏夊亾闁逞屽墮閳绘捇骞嬮敃鈧涵鈧梺鍝勬处濮樸劎绮旈弶鎳ㄥ綊鏁愰崨顖呫倝鏌ｉ妶鍛棦闁轰礁绉撮悾婵嬪礋椤忓棛绀嗛梻浣侯焾缁绘劗绮旈弶鎴犳殾闁绘柨鎲℃刊瀵糕偓骞垮劚閻楁粌顭囬崼鏇熺厵闁硅偐鍋涢埀顒佹礋瀹曠敻顢橀悙鈺傜參闂佺鍩栭崹婵囩珶閺囥垺鐓欓悗娑欘焽婢ь亝绻濊閸嬫捇姊洪棃鈺呮濠殿垳鏅埀顒€鐏氶悧鐘茬暦鐠哄懙搴敄閽樺澹?    /// </summary>
    private void ClampAgentInsideRvoBorder()
    {
        if (IsDead || Agenter == null || !Agenter.navigationEnabled)
        {
            return;
        }

        Vector3 clampedPosition = RvoManager.Instance.ClampPositionInsideBorder(Agenter.pos, Agenter.radiusObst);
        if ((clampedPosition - (Vector3)Agenter.pos).sqrMagnitude > 0.0001f)
        {
            Agenter.pos = clampedPosition;
            Agenter.velocity = Vector3.zero;
        }
    }

    /// <summary>闂佽绻愮换鎰涘Δ鈧悾鐑芥偄閸涘﹤顎撻悗骞垮劚椤︿即顢撳▎鎾寸厱闁圭儤娲樼涵鐐節閳ь剟顢旈崼婵囩€柣蹇曞仧閸嬫捇鎮″▎鎾寸厱闁宠桨绶氶妤併亜閿濆洤浜剧€垫澘瀚板浠嬫晜閼恒儳褰块梻浣瑰缁嬫垿鎯岄崒娑橆嚤闁冲搫鎳庣粈鍌溾偓骞垮劚閻楀﹦鈧艾缍婇弻娑㈠箣閿濆骸娈梺缁樻尭鐎氭澘顫忔繝姘╅柨鏃傜摂濡差垳绱撴担鍝ョ劮闁稿氦宕甸幑銏ゅ礃椤斿吋妲柟鑲╄ˉ濡插懘寮虫导鏉戠骇闁冲搫鍊婚埥澶愭煕濞嗗繑顥㈢€殿噮鍋嗘禒锕傛倷椤掑倸骞嶉梻浣告啞閸旀洟骞婂鈧畷鏇㈠箻椤斿槈?/summary>
    private void ClampAgentOutsideEnemyWall()
    {
        if (IsDead || Agenter == null || !Agenter.navigationEnabled || UnitType == EUnitType.Wall)
        {
            return;
        }

        UnitLogicBase enemyWall = UnitManager.Instance.GetOtherWallLogic(CampType);
        if (enemyWall == null || enemyWall.IsDead)
        {
            return;
        }

        Vector3 wallCenter = UnitManager.Instance.GetWallCenter(enemyWall.CampType);
        Vector3 wallSize = UnitManager.Instance.GetWallSize();
        Vector3 wallForward = enemyWall.CampType == ECampType.Red ? Vector3.forward : Vector3.back;
        float expand = Mathf.Max(0f, Prop.Radius) + BattleDefine.SpawnUnitPadding;
        float minimumDepth = -(wallSize.z * 0.5f + expand);
        float currentDepth = Vector3.Dot(CurPos - wallCenter, wallForward);
        if (currentDepth >= minimumDepth)
        {
            return;
        }

        Vector3 safePosition = CurPos + wallForward * (minimumDepth - currentDepth);
        Agenter.pos = safePosition;
        Agenter.prefVelocity = Vector3.zero;
        Agenter.velocity = Vector3.zero;
    }

    public int ChangeHp(int damage, string dieType, Vector3 beHitPoint)
    {
        if (IsDead)
        {
            return 0;
        }

        bool isAttack = damage < 0;
        if (damage < 0 && Prop.Hp + damage <= 0)
        {
            TryTriggerBeforeDieSkill();
        }
        BuffLogicMachine.ModifyDamage(ref damage);
        int counterDamage = BuffLogicMachine.RecordDamage(damage, isAttack);
        Prop.ChangeHp(damage);
        if (IsDead && BuffLogicMachine.TryPreventDeath())
        {
            SetSearchTarget(null);
            return counterDamage;
        }
        if (IsDead)
        {
            ClearExternalPull();
        }
        if (UnitType == EUnitType.Wall)
        {
            // 城门受击时播放受击表现。
            if (UnitView != null)
            {
                UnitView.BeHitSlash(beHitPoint);
            }
            if (IsDead)
            {
                UnitManager.Instance.NotifyWallDestroyed(CampType);
            }

            return counterDamage;
        }

        if (UnitView != null)
        {
            UnitView.BeHitSlash();
        }
        if (IsDead && StateMachine != null)
            StateMachine.ChangeState(EStateTyep.Die, dieType, beHitPoint);

        return counterDamage;
    }

    public void KillNow(string dieType, Vector3 beHitPoint)
    {
        if (IsDead)
        {
            return;
        }

        Prop.ChangeHp(-Prop.Hp);
        SetSearchTarget(null);
        if (UnitView != null)
        {
            UnitView.BeHitSlash();
        }
        if (StateMachine != null)
        {
            StateMachine.ChangeState(EStateTyep.Die, dieType, beHitPoint);
        }
    }

    private bool TryTriggerBeforeDieSkill()
    {
        if (SkillList.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < SkillList.Count; i++)
        {
            SkillLogicBase skill = SkillList[i];
            if (!skill.IsTriggerBeforeDie)
            {
                continue;
            }

            if (skill.TryTriggerBeforeDie())
            {
                return true;
            }
        }

        return false;
    }
   
    public void TriggerMoveStop()
    {
        Agenter.navigationEnabled = false;
       // Agenter.collisionEnabled = false;
        Agenter.prefVelocity = Vector3.zero;
        Agenter.velocity = Vector3.zero;
        Agenter.maxSpeed = 0;
    }

    public void TriggerMove()
    {
        RestoreAgentRadius();
        Agenter.navigationEnabled = true;
        Agenter.collisionEnabled = true;
    }

    /// <summary>
    /// 缂傚倷鐒﹂弻銊╊敄閸涱厾鏆ら柛鈩冪懁閻掑﹪鏌涢埄鍐炬當缂佲偓鐎ｎ€㈠綊鏁愰崨顖呇囨煃瑜滈崜姘ｉ幒鏃€顐芥い鎰剁畱杩濇繛鎴炴尭閸┾偓ent 闂備礁鎲＄划宀勬儗娓氣偓婵℃挳宕橀钘変虎闂佺粯顨呴悡顒佺瑹閳ь剙鐣烽崷顓涘亾閿濆簼绨奸柛濠呴哺閹便劌鈹戦崟顐㈠闂佺硶鏅涢惌鍌炲箚閸曨垼鏁婇柣锝呰嫰閻忚鲸绻涙潏鍓у埌缂佸鐖奸幃鍧楀幢濞戞?    /// </summary>
    public void TeleportTo(Vector3 position, Vector3 forward)
    {
        if (Agenter == null)
        {
            return;
        }

        // 传送前清理黑洞等外部牵引，避免旧技能状态跟随对象进入新位置。
        ClearExternalPull();

        Vector3 flatForward = forward;
        flatForward.y = 0f;
        if (flatForward.sqrMagnitude <= 0.0001f)
        {
            flatForward = Vector3.forward;
        }
        flatForward.Normalize();

        Agenter.pos = position;
        Agenter.DirtyPos = true;
        Agenter.prefVelocity = flatForward * SoliderCfg.moveSpeed * LogicRatio;
        Agenter.velocity = Agenter.prefVelocity;
        Agenter.navigationEnabled = true;
        Agenter.collisionEnabled = true;
        if (UnitView != null)
        {
            UnitView.SnapToPosition(position);
            UnitView.SetForwardForce(flatForward);
        }
    }

    public void SetCombatRadius()
    {
        float radius = Prop.Radius * Mathf.Clamp(RvoEscapeConfig.CombatRadiusScale, 0.1f, 1f);
        Agenter.radius = radius;
        Agenter.radiusObst = radius;
    }

    public void RestoreAgentRadius()
    {
        Agenter.radius = Prop.Radius;
        Agenter.radiusObst = Prop.Radius;
    }

    public void TriggerDie()
    {
        buffLogicMachine.Die();
        externalPullRemainTime = 0f;
        // 死亡单位不再参与 RVO，避免死亡位置留在模拟队列中并被下一次复用继承。
        RvoManager.Instance?.RemoveAgentImmediately(Agenter);
        Agenter.navigationEnabled = false;
        Agenter.collisionEnabled = false;
        Agenter.prefVelocity = Vector3.zero;
        Agenter.maxSpeed = 0;

        // 英雄死亡后立即把 Agent 移到本阵营出生点，避免死亡期间的 RVO 或外部牵引继续保存死亡点。
        if (SoliderCfg != null && UnitFactory.IsHero(SoliderCfg.id))
        {
            Vector3 resetPosition = new Vector3(0f, -1000f, 0f);
            if (BattleEngine.Instance != null && BattleEngine.Instance.BornConfigIns != null)
            {
                resetPosition = BattleEngine.Instance.BornConfigIns.GetCityLogicPoint(CampType);
                resetPosition = RvoManager.Instance.ClampPositionInsideBorder(resetPosition, 0f);
            }

            Agenter.pos = resetPosition;
            Agenter.DirtyPos = true;
            Agenter.radius = 0f;
            Agenter.radiusObst = 0f;
            Agenter.prefVelocity = Vector3.zero;
            Agenter.velocity = Vector3.zero;
        }
    }

    public void AgentMoveForward()
    {
        AgentMoveForward(Vector3.zero);
    }

    public void AgentMoveForward(Vector3 lateralDirection)
    {
        float agentSpeed = Agenter.saveMaxSpeed * LogicRatio;
        Agenter.maxSpeed = agentSpeed;
        Vector3 forward = TargetForward;
        forward.y = 0f;
        forward.Normalize();
        if (lateralDirection.sqrMagnitude > 0.0001f)
        {
            lateralDirection.y = 0f;
            lateralDirection.Normalize();
            float lateralWeight = Mathf.Max(0f, RvoEscapeConfig.LateralWeight);
            Vector3 escapeForward = forward + lateralDirection * lateralWeight;
            if (Vector3.Dot(escapeForward, forward) <= 0.2f)
            {
                escapeForward = forward + lateralDirection;
            }
            forward = escapeForward.normalized;
        }
        Agenter.prefVelocity = forward * SoliderCfg.moveSpeed * LogicRatio;
    }

    /// <summary>闂備礁鎼粔鐑斤綖婢跺﹦鏆ゅ〒姘ｅ亾闁哄苯锕ら濂稿炊閳哄倻鈧拤D闂備礁鎲＄敮妤冪矙閹寸姷纾介柟鎹愬吹瀹撲線鏌ら幖浣规锭婵炲吋鍨块弻娑㈠籍閸屾碍鐣籾ff闂?/summary>
    public bool AddBuff(int buffCfgId, float duration = -1f)
    {
        if (IsDead || UnitType != EUnitType.Solider)
        {
            return false;
        }

        BuffLogicBase buffLogic = BuffLogicFactory.Create(
            buffCfgId,
            this,
            buffLogicMachine);
        return buffLogicMachine.AddBuff(buffLogic, duration);
    }

    /// <summary>按当前是否持有 Buff 2 或 Buff 4，开关士兵的金色闪烁。</summary>
    public void RefreshBuffColorBlink()
    {
        if (UnitView == null)
        {
            return;
        }

        bool showBlink = buffLogicMachine.HasBuffId(2) || buffLogicMachine.HasBuffId(4);
        UnitView.SetAttackBuffColor(showBlink);
    }

    /// <summary>移除同编号旧 Buff 并创建新的 Buff 实例，供全局事件替换士兵增益使用。</summary>
    public bool ReplaceBuff(int buffCfgId, float duration = -1f)
    {
        if (IsDead || UnitType != EUnitType.Solider)
        {
            return false;
        }

        BuffLogicBase buffLogic = BuffLogicFactory.Create(
            buffCfgId,
            this,
            buffLogicMachine);
        return buffLogicMachine.ReplaceBuff(buffLogic, duration);
    }

    /// <summary>濠电儑绲藉ù鍌炲窗濡ゅ懎鏋佸┑鍌滎焾绾偓闂佸搫娲﹀銊х矓閹绢喗鈷戞い鎰剁稻椤绱掓０婵嗕喊闁哄苯鎳橀幃銏犵暋闁箑鏁介梻浣界毇閸曨偄濮㈤梺鎼炲妼妤犳瓕顣鹃梺鍝勫€婚崕鐢稿磻?/summary>
    public void ChangeLogicRatio(float addValue)
    {
        logicRatio += addValue;
    }

    /// <summary>Buff闂備焦鐪归崹濠氬窗閹版澘鐤鹃柕澶嗘櫅缁狅綁鏌″搴″箰闁稿鎹囬崺鈧い鎺戝缁€鍕煟閹寸倖鎴λ囪鑿愰柛銉ㄦ硾閺嬬喖鏌℃担钘変汗婵″弶鍔欓、娑樷攽閹邦剚鍊庨梻浣姐€€閸嬫捇鎮归崶銊ョ祷婵絽锕ら…鑳槾闁稿鍊濆畷鍐裁洪鍛珫闁诲繒鍋犻崑鎰不娴犲鐓熼柨婵嗘閹冲棛绱掗埀顒傗偓锝庡枛绾惧綊姊婚崒婊呯瘈缂併劋鍗抽弻锟犲焵椤掑嫷鏁嶆繛鎴烆焽濡茬兘姊洪崨濠傜仴缂佺粯鍨垮顐ｃ偅閸愩劎顦╃紓渚囧亜瀹撴攩f闂備焦鐪归崝宀€鈧凹鍙冮、妤€顭ㄩ崨顔煎幑濡炪倖姊归崹婵嬪礆閹烘埈鐔嗛悹楦挎琚梺?/summary>
    public void ChangeAttackBuffValue(int value)
    {
        attackBuffValue += value;
    }

    /// <summary>闂備礁鎼粔鐑斤綖婢跺﹦鏆ゅ〒姘ｅ亾鐎规洩绻濆鏉戭潩鏉堚敩銏ゆ⒑缁洘娅堟繛鍜冪秮閵嗕線宕ㄩ弶鎴犲摋闁荤姴娲﹁ぐ鍐ㄐ掓繝鍥ㄧ厱闁哄啠鍋撶紒瀣箻閸┾偓妞ゆ垼鍎婚崗宀勬煟閵堝骸鏋ら柟宄邦儔閸╁嫰宕橀埡鍌涚槥闂備礁鎲￠崹濂割敋瑜旇矾闁告劦鍠楅悡鍌炵叓閸ャ劍灏伴悗姘叀閺岀喖宕瑰☉妯瑰闂備胶鍘ч悿鍥涢崟顖氱劦妞ゆ巻鍋撶紒澶庢硾椤斿繘鎳栭埡鍌氼€涢梺鎸庣☉鐎氼噣寮抽鍕厵闁搞劍绋戞禍楣冩⒑閻撳海鏋冩俊顐㈠閹垽鍩€椤掑倻妫い鎾寸☉娴滅偓绻涚€靛壊鍎犻柛濠冩礋椤㈡瑦绻濋崶顬?/summary>
    public int GetAttackDamage(float skillDamageRate)
    {
        int finalAttack = Mathf.Max(0, SoliderCfg.atk + attackBuffValue);
        return System.Convert.ToInt32(Mathf.Max(0, finalAttack * skillDamageRate));
    }

    public void SetSearchTarget(UnitLogicBase logic)
    {
        searchTarget = logic;
        if (logic == null)
            searchTargetUId = -1;
        else
            searchTargetUId = logic.UId;
    }

    /// <summary>
    /// 闂備礁婀辩划顖炲礉閹烘埈娼╅柨鏃傛櫕閳绘棃鏌嶈閸撴氨绮欐径鎰垫晜闁糕剝鐟ヨぐ瀣⒑閸濆嫬鏆㈡繛澶嬬洴钘濆┑鐘崇閻掗箖鏌曟繛褍鍠氬Λ鎰版倵濞堝灝鏋熸繛鍙夌箞椤㈡岸顢楅埀顒佹櫏闂佺鐭夋俊鍥╃矆婢跺鈧帒顫濋鐘冲垱缂備緡鍣粻鎴犲弲闂佺粯鍔楅弫鎼佸箹婵傚憡鐓犻柣鎾抽閺嗘瑦绻涢幓鎺撳仴妤犵偞甯熼ˇ鏌ユ煕閳哄偆娈滅€殿噮鍋婂畷濂告偄鏉炴澘鍤遍梻渚€娼荤拹鐔煎礉鐎ｎ剛绠旈柛娑卞枤閳绘棃鏌嶈閸撴盯寮鈧垾鏂款潡娑撻亶鏌ｉ悩杈╃瓘缂佽鲸娲熼幃鐐節濮橆剛顦悗骞垮劚鐎氼剟鍩㈣箛娑欑厽妞ゎ偒鍓欐俊鎼佹煃?    /// </summary>
    public void SetExternalPull(Vector3 direction, float speedMultiplier, float duration)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        externalPullDirection = direction.normalized;
        externalPullMultiplier = Mathf.Max(0f, speedMultiplier);
        externalPullRemainTime = Mathf.Max(externalPullRemainTime, duration);
    }

    /// <summary>缂傚倷鐒﹂弻銊╊敄閸涱厾鏆ら柛鈩冦仠閳ь剚甯″畷銊╊敍濞戞ǚ鍋撻悙宸健婵炴垶鐟ラ悘锔剧磼閳ь剚绻濋崟顓⑩攺婵犮垼娉涢鍛扮亣闂備胶鍘ч悿鍥ㄦ叏閵堝钃熼柨鏇炲€哥粈澶愭煟濡櫣浠涢柣锝呭船椤潡鎳滈悽闈涒拰闂佺瀛╅幐鎶藉箖瑜斿Λ鍐ㄢ槈濮樻墎鏁嶉梻浣瑰缁嬫垿鎳熼鐐村殣闁绘梻鍘х壕缁樼節婵犲倸顏撮柛鎾跺亾缁绘盯宕煎┑鎰壋闂佸搫妫岄崑鎾绘⒑?Agent 濠电偠鎻徊鐣岀矓閺堢數鏄傞梻?/summary>
    public void ClearExternalPull()
    {
        externalPullDirection = Vector3.zero;
        externalPullMultiplier = 0f;
        externalPullRemainTime = 0f;
        if (Agenter == null || IsDead)
        {
            return;
        }

        Agenter.prefVelocity = Vector3.zero;
        Agenter.velocity = Vector3.zero;
        Agenter.maxSpeed = Agenter.saveMaxSpeed * LogicRatio;
    }

    /// <summary>
    /// 闂佽绻愮换鎰涘Δ鍛剭濠电姵鑹剧€氬銇勮箛鎾村窛缂佺姵鐗犻弻锟犲醇閵忕姵鐏佸┑鐐茬墛閸ㄨ泛顕ラ崟顖氬唨妞ゆ挾鍋涙慨銈夋⒑缂佹﹩娈滄繛浣冲懏顫曢柍鍝勫暞鐎氭岸姊洪崹顕呭剳婵犫偓閹绢喗鐓曢柟閭﹀幘閹冲啴鏌涘▎蹇斿gent闂備礁鎼悧蹇涘窗閹邦剨鑰挎繝濠傜墛閻掑鏌ｉ弬鍨Щ妞ゆ柨锕弻銊モ槈濡偐浼囬梺鐐藉劜钃辩紒灞藉船閳规垿宕堕妸锕€顏伴梺姹囧焺閸ㄧ厧锕㈠鈧琌濠电偠鎻紞鈧繛澶嬫礋瀵偊濡舵径瀣罕闂傚倸鐗婄粙鎾剁矚閸ф鐓涢柛灞剧矋閸も偓闂佽鍠楃划鎾翠繆?    /// </summary>
    private void ApplyExternalPull(float dt)
    {
        if (externalPullRemainTime <= 0f)
        {
            return;
        }

        externalPullRemainTime -= dt;
        if (externalPullRemainTime <= 0f || IsDead || Agenter == null)
        {
            externalPullRemainTime = 0f;
            externalPullMultiplier = 0f;
            if (Agenter != null && !IsDead)
            {
                Agenter.prefVelocity = Vector3.zero;
                Agenter.velocity = Vector3.zero;
                Agenter.maxSpeed = Agenter.saveMaxSpeed * LogicRatio;
            }
            return;
        }

        float effectiveSpeed = Agenter.saveMaxSpeed * externalPullMultiplier * LogicRatio;
        Agenter.navigationEnabled = true;
        Agenter.collisionEnabled = true;
        Agenter.maxSpeed = effectiveSpeed;
        Agenter.prefVelocity = externalPullDirection * effectiveSpeed;
    }

    public void SetMoveForward(Vector3 forward)
    {
        forward.y = 0f;
        if (forward.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        moveForward = forward.normalized;
        catchForward = Vector3.zero;
        DirtyForward = true;
    }

    public void AgentMoveForward(Vector3 forward, float speedMultiplier)
    {
        if (Agenter == null)
        {
            return;
        }

        forward.y = 0f;
        if (forward.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        forward.Normalize();
        float safeMultiplier = Mathf.Max(0f, speedMultiplier);
        float effectiveSpeed = Agenter.saveMaxSpeed * safeMultiplier * LogicRatio;
        Agenter.navigationEnabled = true;
        Agenter.collisionEnabled = true;
        Agenter.maxSpeed = effectiveSpeed;
        Agenter.prefVelocity = forward * effectiveSpeed;
    }

    // 闂佽崵濮崇粈浣规櫠娴犲鍋柛鈩冪懅鐏忕敻鎮归崶顏勭毢闁?
    public void SetUnitType(EUnitType unitType)
    {
        eUnitType = unitType;
    }

    // 闂備礁鍚嬮崕鎶藉床閼艰翰浜归柛銉墮缁€鍡涙煏閸繃顥為柣鎺嶇矙閺岋繝宕煎顑垮闂佸搫顦弲婊堝垂閻熸壋鏋旈柟杈鹃檮閸?
    public Vector3 GetClosestPoint(Vector3 attackerPosition)
    {
        if (UnitType != EUnitType.Wall)
        {
            return CurPos;
        }
        Vector3 wallCenter = UnitManager.Instance.GetWallCenter(CampType);
        Vector3 wallSize = UnitManager.Instance.GetWallSize();
        Vector3 point = new Vector3
        (
            Mathf.Clamp(
                attackerPosition.x,
                wallCenter.x - wallSize.x * 0.5f,
                wallCenter.x + wallSize.x * 0.5f
            ),
            attackerPosition.y,
            Mathf.Clamp(
                attackerPosition.z,
                wallCenter.z - wallSize.z * 0.5f,
                wallCenter.z + wallSize.z * 0.5f
            )
        );
        return point;
    }

    /// <summary>
    /// 闂備礁鎲＄敮鍥磹閺嶎厼钃熼柛銉墯閸庡孩銇勯弮鍌涙珪闁搞劌銈搁弻锟犲礋闂堟稓浠╅梺璇″灟缁舵艾鐣烽悜钘壩╅柨鏃囧Г濮ｅ酣姊洪崨濠傜仸婵″弶甯為埀顒€鐏氶悧鐘茬暦閸洖绾ч柟瀛樼箖閺嗐儵姊洪棃娑欘棞闁稿﹦鎳撻埢宥咁潨閳ь剟寮婚崨顓ф僵妞ゆ巻鍋撶紒鈧€ｎ€㈠綊鏁愰崨顖咃綁鎮楅崹顐ょ煉鐎规洩绲挎禒锕傛倷椤掑倸骞嶉梻渚€娼荤粻鎴澪涘Δ鍛殝濞村吋娼欑涵鈧繝鐢靛Т閸婅崵绮ｉ悙鐑樺仯濞撴艾锕︾壕鍧楁煟閿濆拋鐓奸柡浣哥Ф娴狅箓鎮剧仦钘夌濠电姭鎷冮崟顓熷櫗闁诲骸鐏氱划宥夊疾鐠鸿　鏋庨柟鎯х摠閵嗗啴姊洪崫鍕闁稿鎹囧鍫曞煛閸屾氨浠奸梺绋款儜缁插潡骞忕€ｎ喗鏅柛鏇ㄥ幗濮ｅ牓姊?    /// </summary>
    public bool IsTargetInAttackRange(
        UnitLogicBase target,
        float attackRange,
        float extraRange = 0f)
    {
        if (target == null || target.IsDead)
        {
            return false;
        }

        Vector3 targetPoint = target.GetClosestPoint(CurPos);
        Vector3 offset = targetPoint - CurPos;
        offset.y = 0f;

        float effectiveRange = Mathf.Max(0f, attackRange)
            + Mathf.Max(0f, Prop.Radius)
            + Mathf.Max(0f, extraRange);

        if (target.UnitType != EUnitType.Wall)
        {
            effectiveRange += Mathf.Max(0f, target.Prop.Radius);
        }

        return offset.sqrMagnitude <= effectiveRange * effectiveRange;
    }

    /// <summary>
    /// 闂備礁鎲＄敮鍥磹閺嶎厼钃熼柛銉墯閸庡孩銇勯弮鍌涙珪闁搞劌銈搁弻锟犲礋闂堟稓浠╅梺璇″灟閻掞箓骞忛崨顓у悑闁告洦鍙€婢规﹢姊烘潪鎵槮闁哄牜鍓熷濠氭偄鐞涒€充壕婵炴垶顏伴幋婵愭富闁秆勵殔閺勩儵骞栫划瑙勵潑闁哄棔鍗抽弻娑橆潩椤掆偓椤掋垽鏌″畝鈧崰鏍极瀹ュ懐鏆嗛柛鏇ㄤ簽缁辨岸姊虹粙璺ㄧ缂佸娼欓悾鐑芥偄閸涘﹤顎撻悗骞垮劚鐎氼垳绮堢€ｎ€㈢懓顭ㄩ崘鈺婃％闂佸綊顥撻崗妯虹暦濞嗘挻鍤掗柕鍫濇閻涖儵姊洪崫鍕㈡繛灞傚姂閸╃偛鈽夊▎鎰唉闂佹悶鍎崝宥呪枍閺囥垺鐓涢柛灞剧矋閸も偓闂佺粯鎸哥€氭澘顫忔繝姘╅柨婵嗗€告禍?    /// </summary>
    public bool IsTargetBlockedByEnemyWall(UnitLogicBase target)
    {
        if (target == null || target.IsDead || target.UnitType == EUnitType.Wall || target.CampType == CampType)
        {
            return false;
        }

        UnitLogicBase enemyWall = UnitManager.Instance.GetOtherWallLogic(CampType);
        if (enemyWall == null || enemyWall.IsDead)
        {
            return false;
        }

        Vector3 wallCenter = UnitManager.Instance.GetWallCenter(enemyWall.CampType);
        Vector3 wallSize = UnitManager.Instance.GetWallSize();
        float expand = Mathf.Max(0f, Prop.Radius) + BattleDefine.SpawnUnitPadding;
        float halfDepth = wallSize.z * 0.5f + expand;
        Vector3 wallForward = enemyWall.CampType == ECampType.Red ? Vector3.forward : Vector3.back;
        float targetDepth = Vector3.Dot(target.CurPos - wallCenter, wallForward);
        return targetDepth < -halfDepth;
    }

    private void initProp()
    {
        prop = new UnitProp(soliderCfg.hp, soliderCfg.radius, soliderCfg.moveSpeed);
    }

    private void initSkills()
    {
        normalSkill = null;
        skillList.Clear();
        for (int i = 0; i < soliderCfg.skill.Length; i++)
        {
            SkillCfg skillCfg = SkillCfgConfig.Ins.SearchById(soliderCfg.skill[i]);
            if (skillCfg != null)
            {
                SkillLogicBase skill = SkillFactory.CreateSkillLogic(this, skillCfg);
                if (skill == null)
                {
                    continue;
                }

                if (skill.BNormalSkill)
                    normalSkill = skill;
                skillList.Add(skill);
            }
        }
    }
}
