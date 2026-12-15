using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using BookwormAdventures.Core;

namespace BookwormAdventures.Unity
{
    /// <summary>
    /// Authentic PopCap Tome of Knowledge:
    /// Bestiary (all 155 animated creatures), 30 Treasures (tap to equip), 8 Gem Tiers, & Lex Stats/Best Words.
    /// </summary>
    public class TomeOfKnowledgeOverlay : MonoBehaviour
    {
        private GameDatabase _db;
        private AudioManager _audio;
        private Font _font;
        private LexState _lex;
        private CampaignManager _campaign;
        private HallOfFameStats _hof;
        private StoryDialogOverlay _storyDialog;
        private ComicCutsceneOverlay _comicCutscene;
        private Func<int> _getCompletedChapterCount;
        private Action _onClose;

        private GameObject _root;
        private int _tab = 0; // 0=Bestiary, 1=Treasures, 2=Gems, 3=Stats, 4=Clips & Giggles
        private int _bestiaryPage = 0;
        private int _selectedCreatureIdx = 0;
        private int _treasurePage = 0;
        private int _clipsPage = 0;

        private GameObject _bestiaryPanel, _treasuresPanel, _gemsPanel, _statsPanel, _clipsPanel, _creditsCard;
        private readonly Button[] _tabBtns = new Button[5];

        // Clips & Giggles widgets
        private readonly Button[] _clipBtns = new Button[10];
        private readonly Text[] _clipBtnTexts = new Text[10];
        private Text _clipsPageText;

        // Bestiary widgets
        private readonly Button[] _creatureBtns = new Button[12];
        private readonly Text[] _creatureBtnTexts = new Text[12];
        private readonly Image[] _creatureChecks = new Image[12];
        private Text _bestiaryPageText;
        private Image _previewImg;
        private PopCapSpriteAnimator _previewAnim;
        private Text _creatureTitleText;
        private Text _creatureDetailText;

        // Treasures widgets
        private readonly Button[] _trBtns = new Button[10];
        private readonly Image[] _trIcons = new Image[10];
        private readonly Text[] _trNames = new Text[10];
        private Text _trPageText;
        private Text _trDetailText;
        private int _selectedTrIdx = 0;

        // Stats widget
        private Text _statsBodyText;

        public bool IsOpen => _root != null && _root.activeSelf;

        public void Build(Transform parent, GameDatabase db, AudioManager audio, Font font,
            LexState lex, CampaignManager campaign, HallOfFameStats hof, StoryDialogOverlay storyDialog,
            ComicCutsceneOverlay comicCutscene, Func<int> getCompletedChapterCount, Action onClose)
        {
            _db = db; _audio = audio; _font = font; _lex = lex;
            _campaign = campaign; _hof = hof; _storyDialog = storyDialog; _comicCutscene = comicCutscene;
            _getCompletedChapterCount = getCompletedChapterCount;
            _onClose = onClose;

            _root = Panel("TomeOfKnowledge", parent, new Color(0.10f, 0.02f, 0.02f));
            Stretch(_root.GetComponent<RectTransform>());

            // Official PopCap Widescreen Crimson Velvet Side Curtains flanking the 4:3 (800x600) Tome Stage!
            var wcL = Panel("TOKCurtainL", _root.transform, Color.white, _db.GetSprite("Root/widescreen_left"));
            wcL.GetComponent<Image>().raycastTarget = false;
            Rect(wcL.GetComponent<RectTransform>(), 0f, 0f, 0.28f, 1f);
            var wcR = Panel("TOKCurtainR", _root.transform, Color.white, _db.GetSprite("Root/widescreen_right"));
            wcR.GetComponent<Image>().raycastTarget = false;
            Rect(wcR.GetComponent<RectTransform>(), 0.72f, 0f, 1f, 1f);

            var stage = Panel("TOKStage800x600", _root.transform, new Color(0.08f, 0.05f, 0.03f, 0.98f), _db.GetSprite("HOF/background"));
            var stRt = stage.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0.5f, 0f);
            stRt.anchorMax = new Vector2(0.5f, 1f);
            stRt.pivot = new Vector2(0.5f, 0.5f);
            stRt.offsetMin = Vector2.zero;
            stRt.offsetMax = Vector2.zero;
            var arf = stage.AddComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            arf.aspectRatio = 800f / 600f;

            // Top bar with PopCap TOKtitle.png + Back button
            var top = Panel("TOKTop", stage.transform, new Color(0.12f, 0.07f, 0.03f, 0.92f));
            Rect(top.GetComponent<RectTransform>(), 0f, 0.87f, 1f, 1f);

            var backBtn = ImgBtn("TOKBack", top.transform, _db.GetSprite("Sliced/btn_back_normal"), Close);
            Rect(backBtn.GetComponent<RectTransform>(), 0.015f, 0.14f, 0.16f, 0.86f);

            var titleGo = Panel("TOKTitle", top.transform, Color.white, _db.GetSprite("StatsBook/TOKtitle"));
            titleGo.GetComponent<Image>().preserveAspect = true;
            Rect(titleGo.GetComponent<RectTransform>(), 0.22f, 0.10f, 0.78f, 0.90f);

            // 5 Tabs row (Bestiary, Treasures, Gems, Chronicle, Clips & Giggles)
            string[] tabLabels = { "BESTIARY", "TREASURES", "GEMS", "CHRONICLE", "CLIPS" };
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                var b = StyledBtn($"TOKTab_{i}", stage.transform, tabLabels[i], () => SelectTab(idx),
                    null, new Color(0.24f, 0.14f, 0.06f), 13);
                AddOutline(b.gameObject, new Color(0.95f, 0.76f, 0.24f, 0.9f));
                Rect(b.GetComponent<RectTransform>(), 0.025f + i * 0.192f, 0.785f, 0.208f + i * 0.192f, 0.855f);
                _tabBtns[i] = b;
            }

            // Content host frame
            var body = Panel("TOKBody", stage.transform, new Color(0.11f, 0.06f, 0.03f, 0.90f));
            Rect(body.GetComponent<RectTransform>(), 0.03f, 0.03f, 0.97f, 0.77f);
            AddOutline(body, new Color(0.95f, 0.76f, 0.24f, 0.95f));

            BuildBestiaryPanel(body.transform);
            BuildTreasuresPanel(body.transform);
            BuildGemsPanel(body.transform);
            BuildStatsPanel(body.transform);
            BuildClipsPanel(body.transform);

            _root.SetActive(false);
        }

        public void Open()
        {
            _root.transform.SetAsLastSibling();
            _root.SetActive(true);
            _audio.PlaySfx("v_tomeofknowledge", 1.0f);
            SelectTab(_tab);
        }

        public void OpenToTab(int tabIdx)
        {
            _tab = Mathf.Clamp(tabIdx, 0, 4);
            _root.transform.SetAsLastSibling();
            _root.SetActive(true);
            SelectTab(_tab);
        }

        public void Close()
        {
            _audio.PlaySfx("click2", 0.8f);
            _root.SetActive(false);
            _onClose?.Invoke();
        }

        public void HideAll() { if (_root != null) _root.SetActive(false); }

        private void SelectTab(int idx)
        {
            _tab = idx;
            _audio.PlaySfx(_tab == 4 ? "v_clipsandgiggles" : "click1", _tab == 4 ? 0.95f : 0.7f);
            _bestiaryPanel.SetActive(_tab == 0);
            _treasuresPanel.SetActive(_tab == 1);
            _gemsPanel.SetActive(_tab == 2);
            _statsPanel.SetActive(_tab == 3);
            if (_clipsPanel != null) _clipsPanel.SetActive(_tab == 4);
            if (_creditsCard != null) _creditsCard.SetActive(false);
            for (int i = 0; i < 5; i++)
                _tabBtns[i].GetComponent<Image>().color = (i == _tab) ? new Color(0.75f, 0.48f, 0.10f) : new Color(0.22f, 0.12f, 0.05f);

            if (_tab == 0) RefreshBestiary();
            else if (_tab == 1) RefreshTreasures();
            else if (_tab == 3) RefreshStats();
            else if (_tab == 4) RefreshClips();
        }

        private readonly List<CreatureData> _bestiaryList = new List<CreatureData>();

        private List<CreatureData> GetBestiaryList()
        {
            if (_bestiaryList.Count > 0 || _db?.Creatures?.creatures == null) return _bestiaryList;
            foreach (var c in _db.Creatures.creatures)
            {
                if (c == null || string.IsNullOrEmpty(c.id)) continue;
                if (c.id.StartsWith("HydraHead", StringComparison.Ordinal) || c.id.StartsWith("SphinxRiddle", StringComparison.Ordinal))
                    continue;
                _bestiaryList.Add(c);
            }
            return _bestiaryList;
        }

        private void BuildBestiaryPanel(Transform parent)
        {
            _bestiaryPanel = Panel("BestiaryPanel", parent, Color.clear);
            Stretch(_bestiaryPanel.GetComponent<RectTransform>());

            // Left: 12-creature paginated list (2 cols x 6 rows)
            var listHost = Panel("CreatureGrid", _bestiaryPanel.transform, new Color(0.08f, 0.04f, 0.02f, 0.75f));
            Rect(listHost.GetComponent<RectTransform>(), 0.02f, 0.14f, 0.54f, 0.96f);

            var chkSp = _db.GetSprite("Root/checkmark");
            for (int i = 0; i < 12; i++)
            {
                int slot = i;
                int col = i % 2;
                int row = i / 2;
                float x0 = 0.02f + col * 0.49f;
                float y1 = 0.97f - row * 0.16f;
                var b = StyledBtn($"CrBtn_{i}", listHost.transform, "", () =>
                {
                    int gIdx = _bestiaryPage * 12 + slot;
                    var bl = GetBestiaryList();
                    if (gIdx < bl.Count)
                    {
                        _selectedCreatureIdx = gIdx;
                        _audio.PlaySfx("click1", 0.75f);
                        RefreshBestiary();
                    }
                }, null, new Color(0.24f, 0.14f, 0.07f, 0.95f), 14);
                Rect(b.GetComponent<RectTransform>(), x0, y1 - 0.14f, x0 + 0.47f, y1);
                var txt = b.GetComponentInChildren<Text>();
                txt.alignment = TextAnchor.MiddleLeft;
                Rect(txt.rectTransform, 0.06f, 0.05f, 0.84f, 0.95f);

                var chk = Panel("Chk", b.transform, Color.white, chkSp).GetComponent<Image>();
                chk.preserveAspect = true; chk.raycastTarget = false;
                Rect(chk.rectTransform, 0.84f, 0.18f, 0.97f, 0.82f);
                chk.enabled = false;

                _creatureBtns[i] = b;
                _creatureBtnTexts[i] = txt;
                _creatureChecks[i] = chk;
            }

            // Pagination controls
            var prev = StyledBtn("BPrev", _bestiaryPanel.transform, "< PREV", () =>
            {
                int pages = Mathf.Max(1, Mathf.CeilToInt(GetBestiaryList().Count / 12f));
                _bestiaryPage = (_bestiaryPage + pages - 1) % pages;
                _audio.PlaySfx("click2", 0.7f);
                RefreshBestiary();
            }, null, new Color(0.38f, 0.22f, 0.10f), 15);
            Rect(prev.GetComponent<RectTransform>(), 0.02f, 0.03f, 0.16f, 0.12f);

            _bestiaryPageText = Txt("BPage", _bestiaryPanel.transform, 15, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.45f));
            Rect(_bestiaryPageText.rectTransform, 0.17f, 0.03f, 0.39f, 0.12f);

            var next = StyledBtn("BNext", _bestiaryPanel.transform, "NEXT >", () =>
            {
                int pages = Mathf.Max(1, Mathf.CeilToInt(GetBestiaryList().Count / 12f));
                _bestiaryPage = (_bestiaryPage + 1) % pages;
                _audio.PlaySfx("click2", 0.7f);
                RefreshBestiary();
            }, null, new Color(0.38f, 0.22f, 0.10f), 15);
            Rect(next.GetComponent<RectTransform>(), 0.40f, 0.03f, 0.54f, 0.12f);

            // Right: Animated Creature Inspection Card
            var card = Panel("CreatureCard", _bestiaryPanel.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            Rect(card.GetComponent<RectTransform>(), 0.56f, 0.03f, 0.98f, 0.97f);

            _creatureTitleText = Txt("CrTitle", card.transform, 18, TextAnchor.MiddleCenter, new Color(0.22f, 0.08f, 0.02f));
            _creatureTitleText.fontStyle = FontStyle.Bold;
            Rect(_creatureTitleText.rectTransform, 0.16f, 0.80f, 0.84f, 0.94f);

            var prevGo = Panel("CrPreview", card.transform, Color.white);
            _previewImg = prevGo.GetComponent<Image>();
            _previewImg.preserveAspect = true;
            Rect(_previewImg.rectTransform, 0.24f, 0.44f, 0.76f, 0.78f);
            _previewAnim = prevGo.AddComponent<PopCapSpriteAnimator>();
            _previewAnim.Initialize(_previewImg);

            _creatureDetailText = Txt("CrDetail", card.transform, 14, TextAnchor.UpperLeft, new Color(0.16f, 0.07f, 0.02f));
            _creatureDetailText.fontStyle = FontStyle.Bold;
            Rect(_creatureDetailText.rectTransform, 0.155f, 0.13f, 0.845f, 0.44f);
        }

        private void RefreshBestiary()
        {
            var list = GetBestiaryList();
            if (list == null || list.Count == 0) return;
            int pages = Mathf.Max(1, Mathf.CeilToInt(list.Count / 12f));
            _bestiaryPageText.text = $"Page {_bestiaryPage + 1} / {pages}  ({_hof.DefeatedCreatureIds.Count}/{list.Count} Slain)";

            for (int i = 0; i < 12; i++)
            {
                int idx = _bestiaryPage * 12 + i;
                if (idx >= list.Count)
                {
                    _creatureBtns[i].gameObject.SetActive(false);
                    continue;
                }
                _creatureBtns[i].gameObject.SetActive(true);
                var c = list[idx];
                bool sel = idx == _selectedCreatureIdx;
                _creatureBtns[i].GetComponent<Image>().color = sel ? new Color(0.58f, 0.36f, 0.10f) : new Color(0.24f, 0.14f, 0.07f, 0.95f);
                _creatureBtnTexts[i].text = $"{idx + 1}. {c.name}" + (c.isBoss ? " ★" : "");
                _creatureChecks[i].enabled = _hof.DefeatedCreatureIds.Contains(c.id);
            }

            var cur = list[Mathf.Clamp(_selectedCreatureIdx, 0, list.Count - 1)];
            _creatureTitleText.text = cur.name + (cur.isBoss ? "  [BOSS]" : "");
            _previewAnim.LoadCharacter(cur.id, _db, _db.GetEnemySprite(cur), forceResetIdle: true);

            bool slain = _hof.DefeatedCreatureIds.Contains(cur.id);
            string traits = (cur.traits != null && cur.traits.Length > 0) ? string.Join(", ", cur.traits) : "None";
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Book {cur.book}  •  HP: {cur.maxHealth:0.##}  •  XP: {Mathf.Max(1, cur.xp)}  •  {(slain ? "SLAIN" : "NEW")}");
            if (traits != "None") sb.AppendLine($"Traits: {traits}");
            if (cur.attacks != null && cur.attacks.Length > 0)
            {
                sb.Append("Attacks: ");
                int show = Mathf.Min(cur.attacks.Length, 2);
                for (int a = 0; a < show; a++)
                {
                    if (a > 0) sb.Append(", ");
                    sb.Append($"{cur.attacks[a].name} ({cur.attacks[a].damage:0.##})");
                }
                sb.AppendLine();
            }
            string lore = _db.GetCreatureLore(cur.id);
            if (!string.IsNullOrEmpty(lore))
                sb.Append(lore);
            _creatureDetailText.fontSize = 11;
            _creatureDetailText.text = sb.ToString().TrimEnd();
        }

        private void BuildTreasuresPanel(Transform parent)
        {
            _treasuresPanel = Panel("TreasuresPanel", parent, Color.clear);
            Stretch(_treasuresPanel.GetComponent<RectTransform>());

            for (int i = 0; i < 10; i++)
            {
                int slot = i;
                int col = i % 5;
                int row = i / 5;
                float x0 = 0.03f + col * 0.19f;
                float y1 = 0.94f - row * 0.34f;
                var b = StyledBtn($"TomeTr_{i}", _treasuresPanel.transform, "", () =>
                {
                    int idx = _treasurePage * 10 + slot;
                    var arr = _db.Treasures.treasures;
                    if (arr != null && idx < arr.Length)
                    {
                        _selectedTrIdx = idx;
                        var tr = arr[idx];
                        if (_lex.EquippedTreasures.Exists(e => e.id == tr.id))
                            _campaign.UnequipTreasure(tr.id);
                        else
                            _campaign.EquipTreasure(tr.id);
                        _audio.PlaySfx("click1", 0.85f);
                        RefreshTreasures();
                    }
                }, null, new Color(0.22f, 0.14f, 0.08f, 0.95f), 12);
                Rect(b.GetComponent<RectTransform>(), x0, y1 - 0.30f, x0 + 0.175f, y1);

                var ic = Panel("Icon", b.transform, Color.white).GetComponent<Image>();
                ic.preserveAspect = true; ic.raycastTarget = false;
                Rect(ic.rectTransform, 0.16f, 0.30f, 0.84f, 0.94f);

                var nm = Txt("Nm", b.transform, 12, TextAnchor.MiddleCenter, Color.white);
                nm.fontStyle = FontStyle.Bold; nm.raycastTarget = false;
                AddOutline(nm.gameObject, Color.black);
                Rect(nm.rectTransform, 0.04f, 0.04f, 0.96f, 0.30f);

                _trBtns[i] = b; _trIcons[i] = ic; _trNames[i] = nm;
            }

            var prev = StyledBtn("TPrev", _treasuresPanel.transform, "< BOOK", () =>
            {
                _treasurePage = (_treasurePage + 2) % 3;
                _audio.PlaySfx("click2", 0.7f);
                RefreshTreasures();
            }, null, new Color(0.38f, 0.22f, 0.10f), 15);
            Rect(prev.GetComponent<RectTransform>(), 0.03f, 0.04f, 0.15f, 0.14f);

            _trPageText = Txt("TPage", _treasuresPanel.transform, 15, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.45f));
            Rect(_trPageText.rectTransform, 0.16f, 0.04f, 0.32f, 0.14f);

            var next = StyledBtn("TNext", _treasuresPanel.transform, "BOOK >", () =>
            {
                _treasurePage = (_treasurePage + 1) % 3;
                _audio.PlaySfx("click2", 0.7f);
                RefreshTreasures();
            }, null, new Color(0.38f, 0.22f, 0.10f), 15);
            Rect(next.GetComponent<RectTransform>(), 0.33f, 0.04f, 0.45f, 0.14f);

            _trDetailText = Txt("TDetail", _treasuresPanel.transform, 14, TextAnchor.MiddleLeft, new Color(1f, 0.94f, 0.78f));
            _trDetailText.fontStyle = FontStyle.Bold;
            Rect(_trDetailText.rectTransform, 0.47f, 0.03f, 0.97f, 0.24f);
        }

        private void RefreshTreasures()
        {
            var arr = _db.Treasures.treasures;
            if (arr == null || arr.Length == 0) return;
            _trPageText.text = $"Book {_treasurePage + 1} Relics  ({_lex.EquippedTreasures.Count}/3 Equipped)";

            for (int i = 0; i < 10; i++)
            {
                int idx = _treasurePage * 10 + i;
                if (idx >= arr.Length) { _trBtns[i].gameObject.SetActive(false); continue; }
                _trBtns[i].gameObject.SetActive(true);
                var tr = arr[idx];
                bool eq = _lex.EquippedTreasures.Exists(e => e.id == tr.id);
                _trIcons[i].sprite = _db.GetTreasureSprite(idx);
                _trNames[i].text = eq ? $"★ {tr.name}" : tr.name;
                _trBtns[i].GetComponent<Image>().color = eq ? new Color(0.55f, 0.42f, 0.10f) : new Color(0.22f, 0.14f, 0.08f, 0.95f);
            }

            var sel = arr[Mathf.Clamp(_selectedTrIdx, 0, arr.Length - 1)];
            bool isEq = _lex.EquippedTreasures.Exists(e => e.id == sel.id);
            _trDetailText.text = $"{sel.name}  [{(isEq ? "EQUIPPED" : "Tap icon to equip")}]\n{sel.description}";
        }

        private void BuildGemsPanel(Transform parent)
        {
            _gemsPanel = Panel("GemsPanel", parent, Color.clear);
            Stretch(_gemsPanel.GetComponent<RectTransform>());

            var hdr = Txt("GemHdr", _gemsPanel.transform, 20, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.35f));
            hdr.fontStyle = FontStyle.Bold;
            hdr.text = "SPELL LONG WORDS TO FORGE ELEMENTAL GEM TILES!";
            AddOutline(hdr.gameObject, Color.black);
            Rect(hdr.rectTransform, 0.05f, 0.86f, 0.95f, 0.96f);

            (string name, string sprite, string req, string bonus)[] gems =
            {
                ("Amethyst", "Tiles/tile_amethyst", "5+ Letters • +15%", "Weakens Enemy (-25% ATK)"),
                ("Emerald", "Tiles/tile_emerald", "6+ Letters • +20%", "Heals Lex (+0.5 Heart)"),
                ("Sapphire", "Tiles/tile_saphire", "7+ Letters • +25%", "Freezes Enemy (Skips Turn)"),
                ("Garnet", "Tiles/tile_garnet", "8+ Letters • +30%", "Power Surge (+25% Next)"),
                ("Ruby", "Tiles/tile_ruby", "9+ Letters • +35%", "Burns Enemy (0.5/Turn)"),
                ("Crystal", "Tiles/tile_crystal", "10+ Letters • +50%", "Purifies Ailments & Hazard"),
                ("Diamond", "Tiles/tile_diamond", "11+ Letters • +100%", "+1 HP, Purifies & Stuns!"),
                ("Topaz", "Tiles/tile_topaz", "Bonus Tile", "Special Golden Relic Tile")
            };

            for (int i = 0; i < gems.Length; i++)
            {
                int col = i % 4;
                int row = i / 4;
                float x0 = 0.04f + col * 0.235f;
                float y1 = 0.82f - row * 0.40f;
                var card = Panel($"GemCard_{i}", _gemsPanel.transform, new Color(0.18f, 0.11f, 0.06f, 0.94f));
                Rect(card.GetComponent<RectTransform>(), x0, y1 - 0.35f, x0 + 0.215f, y1);
                AddOutline(card, new Color(0.95f, 0.78f, 0.25f, 0.85f));

                var gImg = Panel("GImg", card.transform, Color.white, _db.GetSprite(gems[i].sprite)).GetComponent<Image>();
                gImg.preserveAspect = true;
                Rect(gImg.rectTransform, 0.28f, 0.46f, 0.72f, 0.90f);

                var gTxt = Txt("GTxt", card.transform, 14, TextAnchor.MiddleCenter, Color.white);
                gTxt.fontStyle = FontStyle.Bold;
                gTxt.text = $"{gems[i].name}\n{gems[i].req}\n{gems[i].bonus}";
                Rect(gTxt.rectTransform, 0.05f, 0.05f, 0.95f, 0.46f);
            }
        }

        private void BuildStatsPanel(Transform parent)
        {
            _statsPanel = Panel("StatsPanel", parent, Color.clear);
            Stretch(_statsPanel.GetComponent<RectTransform>());

            var card = Panel("StatsScroll", _statsPanel.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            Rect(card.GetComponent<RectTransform>(), 0.14f, 0.05f, 0.86f, 0.95f);

            var hdr = Txt("StHdr", card.transform, 20, TextAnchor.MiddleCenter, new Color(0.22f, 0.08f, 0.02f));
            hdr.fontStyle = FontStyle.Bold;
            hdr.text = "LEX'S CHRONICLE & BEST WORDS";
            Rect(hdr.rectTransform, 0.18f, 0.80f, 0.82f, 0.94f);

            _statsBodyText = Txt("StBody", card.transform, 16, TextAnchor.UpperLeft, new Color(0.16f, 0.07f, 0.02f));
            _statsBodyText.fontStyle = FontStyle.Bold;
            Rect(_statsBodyText.rectTransform, 0.155f, 0.14f, 0.845f, 0.74f);
        }

        private void RefreshStats()
        {
            string rank = (_db.Constants.rankNames != null && _db.Constants.rankNames.Length > 0)
                ? _db.Constants.rankNames[Mathf.Clamp(_lex.Level - 1, 0, _db.Constants.rankNames.Length - 1)]
                : "Bookworm";
            int chDone = _getCompletedChapterCount != null ? _getCompletedChapterCount() : 0;
            int totalCr = _db.Creatures.creatures != null ? _db.Creatures.creatures.Length : 155;

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Hero: Lex the Bookworm   |   Level {_lex.Level} ({rank})");
            sb.AppendLine($"XP: {_lex.XP}   |   Max Hearts: {_lex.MaxHealth:0.##}   |   Attack: +{_lex.OffenseLevel * 12.5f:0.#}%   |   Defense: -{_lex.DefenseLevel * 10}%");
            sb.AppendLine($"Chapters Cleared: {chDone} / 30   |   Bestiary Slain: {_hof.DefeatedCreatureIds.Count} / {totalCr}");
            sb.AppendLine($"Total Words Spelled: {_hof.TotalWordsSpelled}   |   Total Foes Vanquished: {_hof.TotalEnemiesDefeated}");
            sb.AppendLine($"Longest Word Ever: {(string.IsNullOrEmpty(_hof.LongestWord) ? "—" : _hof.LongestWord)}");
            sb.AppendLine();
            sb.AppendLine("TOP POWER WORDS:");
            if (_hof.TopWords.Count == 0)
                sb.AppendLine("  Spell words in battle to record your highest-damage words!");
            else
            {
                for (int i = 0; i < Mathf.Min(5, _hof.TopWords.Count); i++)
                    sb.AppendLine($"  {i + 1}.  {_hof.TopWords[i].Word}  —  {_hof.TopWords[i].Damage:0.##} Hearts");
            }
            _statsBodyText.text = sb.ToString().TrimEnd();
        }

        private void BuildClipsPanel(Transform parent)
        {
            _clipsPanel = Panel("ClipsPanel", parent, Color.clear);
            Stretch(_clipsPanel.GetComponent<RectTransform>());

            // PopCap Clips & Giggles Title Banner + Credits Button
            var hdrImg = Panel("ClipsTitle", _clipsPanel.transform, Color.white, _db.GetSprite("StatsBook/clipsngiggles_title"));
            hdrImg.GetComponent<Image>().preserveAspect = true;
            Rect(hdrImg.GetComponent<RectTransform>(), 0.04f, 0.81f, 0.56f, 0.97f);

            var credBtn = StyledBtn("CreditsBtn", _clipsPanel.transform, "CREDITS", () =>
            {
                _audio.PlaySfx("click1", 0.85f);
                if (_creditsCard != null) _creditsCard.SetActive(!_creditsCard.activeSelf);
            }, _db.GetSprite("Sliced/dialog_btn_normal"), new Color(0.18f, 0.55f, 0.20f), 16);
            Rect(credBtn.GetComponent<RectTransform>(), 0.76f, 0.83f, 0.96f, 0.95f);

            // 4 Official PopCap Flash Comic-Book Cutscene Replay Buttons (intro, Book 2, Book 3, Grand Finale!)
            var movieStrip = Panel("ComicMoviesStrip", _clipsPanel.transform, new Color(0.16f, 0.05f, 0.08f, 0.90f));
            Rect(movieStrip.GetComponent<RectTransform>(), 0.03f, 0.70f, 0.97f, 0.80f);
            string[] movieIds = { "intro", "book2", "book3", "end" };
            string[] movieNames = { "★ Introduction Comic", "★ Book 2 Intro", "★ Book 3 Intro", "★ Grand Finale" };
            for (int m = 0; m < 4; m++)
            {
                string mid = movieIds[m];
                var mb = StyledBtn($"ComicMovie_{mid}", movieStrip.transform, movieNames[m], () =>
                {
                    _audio.PlaySfx("click1", 0.9f);
                    if (_comicCutscene != null) _comicCutscene.PlayCutscene(mid);
                }, _db.GetSprite("Sliced/dialog_btn_normal"), new Color(0.55f, 0.20f, 0.14f), 13);
                Rect(mb.GetComponent<RectTransform>(), 0.01f + m * 0.246f, 0.10f, 0.244f + m * 0.246f, 0.90f);
            }

            // 10-slot 2x5 paginated Story Cutscene Theater Grid (replays all 34 PopCap story dialogs!)
            var listHost = Panel("ClipsGrid", _clipsPanel.transform, new Color(0.08f, 0.04f, 0.02f, 0.78f));
            Rect(listHost.GetComponent<RectTransform>(), 0.03f, 0.15f, 0.97f, 0.685f);

            for (int i = 0; i < 10; i++)
            {
                int slot = i;
                int col = i % 2;
                int row = i / 2;
                float x0 = 0.02f + col * 0.49f;
                float y1 = 0.96f - row * 0.19f;
                var b = StyledBtn($"ClipBtn_{i}", listHost.transform, "", () =>
                {
                    int idx = _clipsPage * 10 + slot;
                    var arr = _db.AllStoryDialogs;
                    if (arr != null && idx < arr.Length && _storyDialog != null)
                    {
                        _audio.PlaySfx("click1", 0.85f);
                        _storyDialog.PlaySequence(arr[idx].id);
                    }
                }, null, new Color(0.26f, 0.15f, 0.07f, 0.95f), 14);
                Rect(b.GetComponent<RectTransform>(), x0, y1 - 0.16f, x0 + 0.47f, y1);
                var txt = b.GetComponentInChildren<Text>();
                txt.alignment = TextAnchor.MiddleLeft;
                Rect(txt.rectTransform, 0.05f, 0.06f, 0.95f, 0.94f);
                _clipBtns[i] = b;
                _clipBtnTexts[i] = txt;
            }

            var prev = StyledBtn("CPrev", _clipsPanel.transform, "< PREV", () =>
            {
                int pages = Mathf.Max(1, Mathf.CeilToInt((_db.AllStoryDialogs?.Length ?? 1) / 10f));
                _clipsPage = (_clipsPage + pages - 1) % pages;
                _audio.PlaySfx("click2", 0.7f);
                RefreshClips();
            }, null, new Color(0.38f, 0.22f, 0.10f), 15);
            Rect(prev.GetComponent<RectTransform>(), 0.03f, 0.03f, 0.17f, 0.13f);

            _clipsPageText = Txt("CPage", _clipsPanel.transform, 15, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.45f));
            Rect(_clipsPageText.rectTransform, 0.20f, 0.03f, 0.80f, 0.13f);

            var next = StyledBtn("CNext", _clipsPanel.transform, "NEXT >", () =>
            {
                int pages = Mathf.Max(1, Mathf.CeilToInt((_db.AllStoryDialogs?.Length ?? 1) / 10f));
                _clipsPage = (_clipsPage + 1) % pages;
                _audio.PlaySfx("click2", 0.7f);
                RefreshClips();
            }, null, new Color(0.38f, 0.22f, 0.10f), 15);
            Rect(next.GetComponent<RectTransform>(), 0.83f, 0.03f, 0.97f, 0.13f);

            // PopCap Credits Modal Card (clean gold scroll ribbon inside `Root/dialogbox.png`)
            _creditsCard = Panel("CreditsCard", _clipsPanel.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            Rect(_creditsCard.GetComponent<RectTransform>(), 0.16f, 0.06f, 0.84f, 0.94f);

            var crHdr = Txt("CrHdr", _creditsCard.transform, 22, TextAnchor.MiddleCenter, new Color(0.22f, 0.08f, 0.02f));
            crHdr.fontStyle = FontStyle.Bold;
            crHdr.text = "CREDITS";
            Rect(crHdr.rectTransform, 0.20f, 0.80f, 0.80f, 0.95f);

            var crTxt = Txt("CrBody", _creditsCard.transform, 15, TextAnchor.MiddleCenter, new Color(0.18f, 0.07f, 0.02f));
            crTxt.fontStyle = FontStyle.Bold;
            crTxt.text = "BOOKWORM ADVENTURES DELUXE\n\nOriginal Game Design, Art, Story & Audio:\nPopCap Games, Inc.\n\nComplete Unity 6 Android Touch Port:\nAll 3 Books • 30 Chapters • 155 Animated Creatures\n30 Treasures • 34 Story Cutscenes • 167,624 Words\nTimed Arena Mode • 3 Mini-Games • Hall of Fame";
            Rect(crTxt.rectTransform, 0.14f, 0.26f, 0.86f, 0.76f);

            var crClose = StyledBtn("CrClose", _creditsCard.transform, "CLOSE", () =>
            {
                _audio.PlaySfx("click2", 0.8f);
                _creditsCard.SetActive(false);
            }, _db.GetSprite("Sliced/dialog_btn_normal"), new Color(0.18f, 0.55f, 0.20f), 16);
            Rect(crClose.GetComponent<RectTransform>(), 0.36f, 0.14f, 0.64f, 0.26f);
            _creditsCard.SetActive(false);
        }

        private void RefreshClips()
        {
            var arr = _db.AllStoryDialogs;
            int total = arr != null ? arr.Length : 0;
            int pages = Mathf.Max(1, Mathf.CeilToInt(total / 10f));
            _clipsPageText.text = $"Story Cutscene Theater — Page {_clipsPage + 1} / {pages}  ({total} PopCap Clips — Tap any to replay!)";

            for (int i = 0; i < 10; i++)
            {
                int idx = _clipsPage * 10 + i;
                if (arr == null || idx >= arr.Length)
                {
                    _clipBtns[i].gameObject.SetActive(false);
                    continue;
                }
                _clipBtns[i].gameObject.SetActive(true);
                var seq = arr[idx];
                int count = seq.lines != null ? seq.lines.Length : 0;
                _clipBtnTexts[i].text = $"▶  {idx + 1}. {seq.title}  ({count} lines)";
            }
        }

        private GameObject Panel(string n, Transform p, Color c, Sprite s = null)
        {
            var go = new GameObject(n); go.transform.SetParent(p, false);
            var img = go.AddComponent<Image>(); img.color = c; if (s != null) img.sprite = s; return go;
        }
        private Text Txt(string n, Transform p, int sz, TextAnchor a, Color c)
        {
            var go = new GameObject(n); go.transform.SetParent(p, false);
            var t = go.AddComponent<Text>(); t.font = _font; t.fontSize = sz; t.alignment = a; t.color = c; return t;
        }
        private Button ImgBtn(string n, Transform p, Sprite s, UnityEngine.Events.UnityAction act)
        {
            var go = Panel(n, p, Color.white, s); go.GetComponent<Image>().preserveAspect = true;
            var b = go.AddComponent<Button>(); b.onClick.AddListener(act); return b;
        }
        private Button StyledBtn(string n, Transform p, string lbl, UnityEngine.Events.UnityAction act, Sprite s, Color fb, int sz)
        {
            var go = Panel(n, p, s != null ? Color.white : fb, s);
            var b = go.AddComponent<Button>(); b.onClick.AddListener(act);
            var t = Txt("Lbl", go.transform, sz, TextAnchor.MiddleCenter, Color.white);
            t.fontStyle = FontStyle.Bold; t.text = lbl; AddOutline(t.gameObject, Color.black); Stretch(t.rectTransform); return b;
        }
        private static void AddOutline(GameObject go, Color c) { var o = go.AddComponent<Outline>(); o.effectColor = c; o.effectDistance = new Vector2(1.5f, -1.5f); }
        private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        private static void Rect(RectTransform r, float x0, float y0, float x1, float y1) { r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = r.offsetMax = Vector2.zero; }
    }
}
