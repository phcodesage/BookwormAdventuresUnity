using System;
using UnityEngine;
using UnityEngine.UI;

namespace BookwormAdventures.Unity
{
    /// <summary>
    /// Authentic PopCap Options (independent Music & SFX volume sliders + Mute toggle)
    /// and How To Play modal using extracted PopCap UI art.
    /// </summary>
    public class OptionsAndHelpOverlay : MonoBehaviour
    {
        private GameDatabase _db;
        private AudioManager _audio;
        private Font _font;

        private GameObject _optionsRoot;
        private GameObject _helpRoot;
        private Slider _musicSlider;
        private Slider _sfxSlider;
        private Text _musicValText;
        private Text _sfxValText;
        private Text _muteLabelText;

        public bool IsOpen => (_optionsRoot != null && _optionsRoot.activeSelf) || (_helpRoot != null && _helpRoot.activeSelf);

        public void Build(Transform parent, GameDatabase db, AudioManager audio, Font font)
        {
            _db = db; _audio = audio; _font = font;
            BuildOptions(parent);
            BuildHowToPlay(parent);
        }

        private void BuildOptions(Transform parent)
        {
            _optionsRoot = Panel("OptionsOverlay", parent, new Color(0f, 0f, 0f, 0.72f));
            Stretch(_optionsRoot.GetComponent<RectTransform>());

            var optStage = new GameObject("OptStage43");
            optStage.transform.SetParent(_optionsRoot.transform, false);
            var osRt = optStage.AddComponent<RectTransform>();
            osRt.anchorMin = new Vector2(0.5f, 0f); osRt.anchorMax = new Vector2(0.5f, 1f);
            osRt.offsetMin = Vector2.zero; osRt.offsetMax = Vector2.zero;
            var osArf = optStage.AddComponent<AspectRatioFitter>();
            osArf.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            osArf.aspectRatio = 800f / 600f;

            var box = Panel("OptionsBox", optStage.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            Rect(box.GetComponent<RectTransform>(), 0.12f, 0.08f, 0.88f, 0.92f);

            var title = Panel("OptTitle", box.transform, Color.white, _db.GetSprite("Root/options_title"));
            title.GetComponent<Image>().preserveAspect = true;
            Rect(title.GetComponent<RectTransform>(), 0.26f, 0.80f, 0.74f, 0.95f);

            // Music Volume Slider
            var mLbl = Txt("MLbl", box.transform, 18, TextAnchor.MiddleLeft, new Color(0.18f, 0.08f, 0.02f));
            mLbl.fontStyle = FontStyle.Bold; mLbl.text = "MUSIC VOLUME";
            Rect(mLbl.rectTransform, 0.14f, 0.65f, 0.65f, 0.74f);

            _musicValText = Txt("MVal", box.transform, 18, TextAnchor.MiddleRight, new Color(0.18f, 0.08f, 0.02f));
            _musicValText.fontStyle = FontStyle.Bold;
            Rect(_musicValText.rectTransform, 0.68f, 0.65f, 0.86f, 0.74f);

            _musicSlider = CreatePopCapSlider(box.transform, "MusicSlider", 0.14f, 0.56f, 0.86f, 0.65f, v =>
            {
                _audio.SetMusicVolume(v);
                _musicValText.text = $"{Mathf.RoundToInt(v * 100)}%";
            });

            // SFX Volume Slider
            var sLbl = Txt("SLbl", box.transform, 18, TextAnchor.MiddleLeft, new Color(0.18f, 0.08f, 0.02f));
            sLbl.fontStyle = FontStyle.Bold; sLbl.text = "SOUND EFFECTS";
            Rect(sLbl.rectTransform, 0.14f, 0.45f, 0.65f, 0.54f);

            _sfxValText = Txt("SVal", box.transform, 18, TextAnchor.MiddleRight, new Color(0.18f, 0.08f, 0.02f));
            _sfxValText.fontStyle = FontStyle.Bold;
            Rect(_sfxValText.rectTransform, 0.68f, 0.45f, 0.86f, 0.54f);

            _sfxSlider = CreatePopCapSlider(box.transform, "SfxSlider", 0.14f, 0.36f, 0.86f, 0.45f, v =>
            {
                _audio.SetSfxVolume(v);
                _sfxValText.text = $"{Mathf.RoundToInt(v * 100)}%";
            });

            var btnSp = _db.GetSprite("Sliced/dialog_btn_normal");
            var muteBtn = StyledBtn("OptMuteBtn", box.transform, "MUTE ALL AUDIO: OFF", () =>
            {
                _audio.ToggleMute();
                _muteLabelText.text = _audio.IsMuted ? "MUTE ALL AUDIO: ON" : "MUTE ALL AUDIO: OFF";
                if (!_audio.IsMuted) _audio.PlaySfx("click1", 0.8f);
            }, btnSp, new Color(0.32f, 0.24f, 0.45f), 17);
            _muteLabelText = muteBtn.GetComponentInChildren<Text>();
            Rect(muteBtn.GetComponent<RectTransform>(), 0.16f, 0.24f, 0.84f, 0.34f);

            var helpBtn = StyledBtn("OptHelpBtn", box.transform, "HOW TO PLAY", () =>
            {
                _audio.PlaySfx("click1", 0.85f);
                _optionsRoot.SetActive(false);
                OpenHowToPlay();
            }, btnSp, new Color(0.20f, 0.44f, 0.55f), 17);
            Rect(helpBtn.GetComponent<RectTransform>(), 0.16f, 0.13f, 0.49f, 0.22f);

            var doneBtn = StyledBtn("OptDoneBtn", box.transform, "DONE", () =>
            {
                _audio.PlaySfx("click2", 0.85f);
                PlayerPrefs.Save();
                _optionsRoot.SetActive(false);
            }, btnSp, new Color(0.18f, 0.55f, 0.24f), 17);
            Rect(doneBtn.GetComponent<RectTransform>(), 0.51f, 0.13f, 0.84f, 0.22f);

            _optionsRoot.SetActive(false);
        }

        private void BuildHowToPlay(Transform parent)
        {
            _helpRoot = Panel("HowToPlayOverlay", parent, new Color(0f, 0f, 0f, 0.72f));
            Stretch(_helpRoot.GetComponent<RectTransform>());

            var hStage = new GameObject("HelpStage43");
            hStage.transform.SetParent(_helpRoot.transform, false);
            var hsRt = hStage.AddComponent<RectTransform>();
            hsRt.anchorMin = new Vector2(0.5f, 0f); hsRt.anchorMax = new Vector2(0.5f, 1f);
            hsRt.offsetMin = Vector2.zero; hsRt.offsetMax = Vector2.zero;
            var hsArf = hStage.AddComponent<AspectRatioFitter>();
            hsArf.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            hsArf.aspectRatio = 800f / 600f;

            var box = Panel("HelpBox", hStage.transform, Color.white, _db.GetSprite("Root/dialogbox"));
            Rect(box.GetComponent<RectTransform>(), 0.06f, 0.06f, 0.94f, 0.94f);

            var title = Panel("HTitle", box.transform, Color.white, _db.GetSprite("Root/title_howtoplay"));
            title.GetComponent<Image>().preserveAspect = true;
            Rect(title.GetComponent<RectTransform>(), 0.24f, 0.80f, 0.76f, 0.94f);

            var body = Txt("HBody", box.transform, 16, TextAnchor.UpperLeft, new Color(0.16f, 0.07f, 0.02f));
            body.fontStyle = FontStyle.Bold;
            body.text =
                "• SPELL WORDS TO ATTACK: Tap or drag across ANY letter tiles on the 4×4 board — tiles do NOT need to touch! Tap any tile on the Stone Altar to remove it.\n\n" +
                "• FORGE GEMS: 5+ letter words spawn elemental Gem tiles (Amethyst +15% up to Diamond +100%!) and 6+ letter / rare-letter Bonus Words heal Lex.\n\n" +
                "• POTIONS & TREASURES: Use Health (+2 HP), Power Up (×2 next word), and Purify (clears ailments & hazards). Equip up to 3 Treasures on the Map or Tome of Knowledge.\n\n" +
                "• TOUCH LEX OR ENEMIES: Tap Lex in battle for stats & fun reactions; tap any Enemy to inspect their HP, traits, and attacks.\n\n" +
                "• ARENA & MINI-GAMES: Test your speed in Timed Arena Mode, or win bonus Adventure potions in Moxie's 3 Mini-Games!";
            Rect(body.rectTransform, 0.145f, 0.22f, 0.855f, 0.76f);

            var closeBtn = StyledBtn("HCloseBtn", box.transform, "GOT IT!", () =>
            {
                _audio.PlaySfx("click1", 0.85f);
                _helpRoot.SetActive(false);
            }, _db.GetSprite("Sliced/dialog_btn_normal"), new Color(0.18f, 0.55f, 0.24f), 19);
            Rect(closeBtn.GetComponent<RectTransform>(), 0.30f, 0.11f, 0.70f, 0.20f);

            _helpRoot.SetActive(false);
        }

        public void OpenOptions()
        {
            _optionsRoot.transform.SetAsLastSibling();
            _musicSlider.SetValueWithoutNotify(_audio.MusicVolume);
            _sfxSlider.SetValueWithoutNotify(_audio.SfxVolume);
            _musicValText.text = $"{Mathf.RoundToInt(_audio.MusicVolume * 100)}%";
            _sfxValText.text = $"{Mathf.RoundToInt(_audio.SfxVolume * 100)}%";
            _muteLabelText.text = _audio.IsMuted ? "MUTE ALL AUDIO: ON" : "MUTE ALL AUDIO: OFF";
            _optionsRoot.SetActive(true);
            _audio.PlaySfx("v_options", 0.9f);
        }

        public void OpenHowToPlay()
        {
            _helpRoot.transform.SetAsLastSibling();
            _helpRoot.SetActive(true);
        }

        public void HideAll()
        {
            if (_optionsRoot != null) _optionsRoot.SetActive(false);
            if (_helpRoot != null) _helpRoot.SetActive(false);
        }

        private Slider CreatePopCapSlider(Transform parent, string name, float x0, float y0, float x1, float y1, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            Rect(rt, x0, y0, x1, y1);

            var bg = Panel("Track", go.transform, Color.white, _db.GetSprite("Root/slidertrack"));
            Rect(bg.GetComponent<RectTransform>(), 0f, 0.15f, 1f, 0.85f);

            var fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(go.transform, false);
            Rect(fillArea.AddComponent<RectTransform>(), 0.04f, 0.30f, 0.96f, 0.70f);
            var fill = Panel("Fill", fillArea.transform, new Color(0.28f, 0.82f, 0.25f, 0.88f));
            Stretch(fill.GetComponent<RectTransform>());

            var handleArea = new GameObject("HandleArea");
            handleArea.transform.SetParent(go.transform, false);
            Rect(handleArea.AddComponent<RectTransform>(), 0.04f, 0f, 0.96f, 1f);
            var handle = Panel("Thumb", handleArea.transform, Color.white, _db.GetSprite("Root/sliderthumb"));
            handle.GetComponent<Image>().preserveAspect = true;
            handle.GetComponent<RectTransform>().sizeDelta = new Vector2(34, 34);

            var sl = go.AddComponent<Slider>();
            sl.minValue = 0f;
            sl.maxValue = 1f;
            sl.fillRect = fill.GetComponent<RectTransform>();
            sl.handleRect = handle.GetComponent<RectTransform>();
            sl.targetGraphic = handle.GetComponent<Image>();
            sl.onValueChanged.AddListener(onChanged);
            return sl;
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
