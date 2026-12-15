using System;
using System.Collections.Generic;
using System.Linq;
using BookwormAdventures.Core;
using UnityEngine;
using UnityEngine.UI;

namespace BookwormAdventures.Unity
{
    /// <summary>The three bonus mini-games: Word Master, Letter Rip, Link 'n Spell. Pure uGUI, built at runtime.</summary>
    public class MiniGames : MonoBehaviour
    {
        private GameDatabase _db;
        private AudioManager _audio;
        private WordDictionary _dict;
        private Font _font;
        private Action _onClose;
        private GameObject _root, _menu, _play;
        private Transform _playHost;
        private System.Random _rng = new System.Random();

        private enum Mode { None, WordMaster, LetterRip, LinkNSpell }
        private Mode _mode;
        private Text _title, _status, _scoreText, _timeText, _wordText;
        private RectTransform _timerFill;
        private float _timeLeft, _timeTotal;
        private int _score;
        private bool _over;

        // shared letter buttons
        private readonly List<Button> _letterBtns = new List<Button>();
        private readonly List<char> _letters = new List<char>();
        private readonly List<int> _chain = new List<int>();

        // word master
        private string _secret;
        private int _turn;
        private const int WmLen = 5, WmTurns = 8;
        private string _guess = "";
        private Image[,] _wmCells;
        private Text[,] _wmText;

        public bool IsOpen => _root != null && _root.activeSelf;
        public string DebugState => $"{_mode} score={_score} over={_over} chain={_chain.Count}";

        public void Build(Transform parent, GameDatabase db, AudioManager audio, Font font, Action onClose)
        {
            _db = db; _audio = audio; _font = font; _onClose = onClose; _dict = db.Dictionary;
            _root = Panel("MiniGamesScreen", parent, new Color(0.10f, 0.07f, 0.05f), db.GetSprite("MiniGames/tentbackground"));
            Stretch(_root.GetComponent<RectTransform>());
            _root.SetActive(false);

            _menu = Panel("Menu", _root.transform, Color.clear);
            Stretch(_menu.GetComponent<RectTransform>());
            var head = Label(_menu.transform, "BONUS MINI-GAMES", 44, new Color(1f, 0.88f, 0.22f), 0.1f, 0.78f, 0.9f, 0.94f);
            head.fontStyle = FontStyle.Bold;
            Btn(_menu.transform, "WORD MASTER\nGuess the hidden 5-letter word", () => Begin(Mode.WordMaster), 0.08f, 0.30f, 0.34f, 0.72f, new Color(0.62f, 0.20f, 0.14f));
            Btn(_menu.transform, "LETTER RIP\nBeat the clock, rip big words", () => Begin(Mode.LetterRip), 0.37f, 0.30f, 0.63f, 0.72f, new Color(0.20f, 0.45f, 0.22f));
            Btn(_menu.transform, "LINK 'N SPELL\nChain neighbouring letters", () => Begin(Mode.LinkNSpell), 0.66f, 0.30f, 0.92f, 0.72f, new Color(0.18f, 0.32f, 0.60f));
            Btn(_menu.transform, "BACK", Close, 0.38f, 0.07f, 0.62f, 0.20f, new Color(0.35f, 0.25f, 0.12f));

            _play = Panel("Play", _root.transform, Color.clear);
            Stretch(_play.GetComponent<RectTransform>());
            _play.SetActive(false);
            _playHost = _play.transform;
        }

        public void Open()
        {
            _root.SetActive(true);
            _menu.SetActive(true);
            _play.SetActive(false);
            _mode = Mode.None;
            _audio.PlaySfx("v_minigames", 1f);
        }

        private void HideAll() { if (_root != null) _root.SetActive(false); }

        private void Close()
        {
            _audio.PlaySfx("click1", 0.8f);
            if (_play.activeSelf) { _play.SetActive(false); _menu.SetActive(true); _mode = Mode.None; return; }
            _root.SetActive(false);
            _onClose?.Invoke();
        }

        // ---------------------------------------------------------------- shared play scaffold
        private void Begin(Mode m)
        {
            _audio.PlaySfx("click2", 0.8f);
            _mode = m; _over = false; _score = 0; _guess = ""; _chain.Clear(); _letters.Clear(); _letterBtns.Clear();
            for (int i = _playHost.childCount - 1; i >= 0; i--) Destroy(_playHost.GetChild(i).gameObject);
            _menu.SetActive(false); _play.SetActive(true);

            string name = m == Mode.WordMaster ? "WORD MASTER" : m == Mode.LetterRip ? "LETTER RIP" : "LINK 'N SPELL";
            _title = Label(_playHost, name, 36, new Color(1f, 0.88f, 0.22f), 0.2f, 0.88f, 0.8f, 0.99f);
            _title.fontStyle = FontStyle.Bold;
            _scoreText = Label(_playHost, "", 26, Color.white, 0.02f, 0.88f, 0.22f, 0.99f);
            _timeText = Label(_playHost, "", 26, Color.white, 0.78f, 0.88f, 0.98f, 0.99f);
            _status = Label(_playHost, "", 22, new Color(1f, 0.95f, 0.8f), 0.16f, 0.005f, 0.58f, 0.075f);
            Btn(_playHost, "QUIT", Close, 0.02f, 0.01f, 0.14f, 0.09f, new Color(0.35f, 0.25f, 0.12f));

            if (m == Mode.WordMaster) BeginWordMaster();
            else { BeginTimed(m); Rect(_status.rectTransform, 0.1f, 0.60f, 0.9f, 0.67f); }
        }

        private void Update()
        {
            if (_mode == Mode.None || _mode == Mode.WordMaster || _over || !_play.activeSelf) return;
            _timeLeft -= Time.unscaledDeltaTime;
            if (_timeLeft <= 0f) { _timeLeft = 0f; Finish(); }
            if (_timerFill != null) _timerFill.anchorMax = new Vector2(Mathf.Clamp01(_timeLeft / _timeTotal), 1f);
            _timeText.text = $"TIME {Mathf.CeilToInt(_timeLeft)}";
        }

        private void Finish()
        {
            _over = true;
            bool good = _mode == Mode.WordMaster ? _score > 0 : _score >= 40;
            _audio.PlaySfx(good ? "crowdcheer" : "buzzer", 0.9f);
            var banner = Panel("Result", _playHost, new Color(0f, 0f, 0f, 0.82f));
            Stretch(banner.GetComponent<RectTransform>());
            var spr = _db.GetSprite(good ? "MiniGames/title_welldone" : "MiniGames/title_toobad");
            var t = Label(banner.transform, (spr != null ? "" : (good ? "WELL DONE!\n" : "TOO BAD!\n")) + $"Score: {_score}", 48, new Color(1f, 0.88f, 0.22f), 0.1f, 0.45f, 0.9f, 0.85f);
            t.fontStyle = FontStyle.Bold;
            if (spr != null) { var im = Panel("Title", banner.transform, Color.white, spr).GetComponent<Image>(); im.preserveAspect = true; Rect(im.rectTransform, 0.3f, 0.7f, 0.7f, 0.98f); t.rectTransform.anchorMax = new Vector2(0.9f, 0.62f); }
            Btn(banner.transform, "PLAY AGAIN", () => Begin(_mode), 0.2f, 0.12f, 0.45f, 0.30f, new Color(0.18f, 0.55f, 0.26f));
            Btn(banner.transform, "MENU", Close, 0.55f, 0.12f, 0.8f, 0.30f, new Color(0.62f, 0.20f, 0.14f));
            if (good) _audio.PlaySfx("chaching", 0.9f);
        }

        // ---------------------------------------------------------------- Word Master (hidden-word guessing)
        private void BeginWordMaster()
        {
            _secret = _dict.PickRandom(WmLen, _rng) ?? "WORLD";
            _turn = 0;
            _scoreText.text = $"TURN 1/{WmTurns}";
            _timeText.text = "";
            _status.text = "Type a 5-letter word. Green = right spot, gold = wrong spot.";
            _wmCells = new Image[WmTurns, WmLen];
            _wmText = new Text[WmTurns, WmLen];
            for (int r = 0; r < WmTurns; r++)
                for (int c = 0; c < WmLen; c++)
                {
                    float x0 = 0.04f + c * 0.075f, y1 = 0.86f - r * 0.1f;
                    var cell = Panel($"Cell{r}_{c}", _playHost, new Color(0.25f, 0.17f, 0.1f, 0.9f));
                    Rect(cell.GetComponent<RectTransform>(), x0, y1 - 0.09f, x0 + 0.07f, y1);
                    _wmCells[r, c] = cell.GetComponent<Image>();
                    _wmText[r, c] = Label(cell.transform, "", 30, Color.white, 0, 0, 1, 1);
                    _wmText[r, c].fontStyle = FontStyle.Bold;
                }
            BuildKeyboard(0.45f, 0.18f, 0.99f, 0.84f, OnWmKey);
            Btn(_playHost, "SUBMIT", WmSubmit, 0.45f, 0.08f, 0.70f, 0.17f, new Color(0.18f, 0.55f, 0.26f));
            Btn(_playHost, "BACK", () => { if (_guess.Length > 0) { _guess = _guess.Substring(0, _guess.Length - 1); WmShow(); } }, 0.72f, 0.08f, 0.97f, 0.17f, new Color(0.62f, 0.20f, 0.14f));
        }

        private void BuildKeyboard(float x0, float y0, float x1, float y1, Action<char> onKey)
        {
            string[] rows = { "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };
            float rh = (y1 - y0) / 3f;
            for (int r = 0; r < 3; r++)
            {
                float rw = (x1 - x0) / 10f;
                float off = x0 + (10 - rows[r].Length) * rw / 2f;
                for (int i = 0; i < rows[r].Length; i++)
                {
                    char ch = rows[r][i];
                    Btn(_playHost, ch.ToString(), () => onKey(ch), off + i * rw + 0.002f, y1 - (r + 1) * rh + 0.01f, off + (i + 1) * rw - 0.002f, y1 - r * rh - 0.01f, new Color(0.40f, 0.27f, 0.14f));
                }
            }
        }

        private void OnWmKey(char c)
        {
            if (_over || _guess.Length >= WmLen) return;
            _audio.PlaySfx("click1", 0.6f);
            _guess += c; WmShow();
        }

        private void WmShow()
        {
            for (int c = 0; c < WmLen; c++) _wmText[_turn, c].text = c < _guess.Length ? _guess[c].ToString() : "";
        }

        private void WmSubmit()
        {
            if (_over) return;
            if (_guess.Length != WmLen || !_dict.IsValidWord(_guess)) { _audio.PlaySfx("buzzer", 0.7f); _status.text = _guess.Length != WmLen ? "Need 5 letters." : $"'{_guess}' is not in the dictionary."; return; }
            var used = new bool[WmLen];
            var res = new int[WmLen]; // 2 right spot, 1 wrong spot
            for (int i = 0; i < WmLen; i++) if (_guess[i] == _secret[i]) { res[i] = 2; used[i] = true; }
            for (int i = 0; i < WmLen; i++)
            {
                if (res[i] == 2) continue;
                for (int j = 0; j < WmLen; j++) if (!used[j] && _guess[i] == _secret[j]) { res[i] = 1; used[j] = true; break; }
            }
            for (int i = 0; i < WmLen; i++)
                _wmCells[_turn, i].color = res[i] == 2 ? new Color(0.2f, 0.62f, 0.25f) : res[i] == 1 ? new Color(0.78f, 0.6f, 0.12f) : new Color(0.3f, 0.3f, 0.3f);
            if (_guess == _secret)
            {
                _score = (WmTurns - _turn) * 25;
                _scoreText.text = $"SCORE {_score}";
                Finish();
                return;
            }
            _turn++; _guess = "";
            if (_turn >= WmTurns) { _score = 0; _status.text = $"The word was {_secret}."; Finish(); return; }
            _scoreText.text = $"TURN {_turn + 1}/{WmTurns}";
            _status.text = "Not quite - try again!";
            _audio.PlaySfx("click2", 0.7f);
        }

        // ---------------------------------------------------------------- Letter Rip + Link 'n Spell (timed boards)
        private int _cols, _rows;

        private void BeginTimed(Mode m)
        {
            _timeTotal = _timeLeft = m == Mode.LetterRip ? 60f : 75f;
            _cols = m == Mode.LetterRip ? 6 : 5;
            _rows = m == Mode.LetterRip ? 2 : 5;
            var bar = Panel("TimerBack", _playHost, new Color(0f, 0f, 0f, 0.5f));
            Rect(bar.GetComponent<RectTransform>(), 0.2f, 0.80f, 0.8f, 0.86f);
            var fill = Panel("TimerFill", bar.transform, new Color(0.95f, 0.75f, 0.15f), _db.GetSprite("MiniGames/timer_fillbar"));
            Stretch(fill.GetComponent<RectTransform>());
            _timerFill = fill.GetComponent<RectTransform>();
            _wordText = Label(_playHost, "", 40, Color.white, 0.1f, 0.68f, 0.9f, 0.79f);
            _wordText.fontStyle = FontStyle.Bold;
            _status.text = m == Mode.LetterRip ? "Spell words from the rack - longer words rip more points!" : "Tap neighbouring letters to chain a word.";
            for (int i = 0; i < _cols * _rows; i++) _letters.Add(RandomLetter());
            BuildBoard();
            Btn(_playHost, "SUBMIT", TimedSubmit, 0.60f, 0.01f, 0.80f, 0.09f, new Color(0.18f, 0.55f, 0.26f));
            Btn(_playHost, "CLEAR", () => { _chain.Clear(); RefreshBoard(); }, 0.82f, 0.01f, 0.98f, 0.09f, new Color(0.62f, 0.20f, 0.14f));
            RefreshBoard();
        }

        private char RandomLetter()
        {
            const string pool = "EEEEEEEEEEEEAAAAAAAAAIIIIIIIIOOOOOOOONNNNNNRRRRRRTTTTTTLLLLSSSSUUUUDDDDGGGBBCCMMPPFFHHVVWWYYKJXQZ";
            char c = pool[_rng.Next(pool.Length)];
            return c == 'Q' ? 'U' : c;
        }

        private void BuildBoard()
        {
            float bw = _mode == Mode.LetterRip ? 0.13f : 0.12f;
            float bh = _mode == Mode.LetterRip ? 0.22f : 0.10f;
            float x0 = 0.5f - bw * _cols / 2f, yTop = _mode == Mode.LetterRip ? 0.52f : 0.59f;
            for (int i = 0; i < _cols * _rows; i++)
            {
                int idx = i, r = i / _cols, c = i % _cols;
                var b = Btn(_playHost, "", () => OnTimedTap(idx), x0 + c * bw + 0.004f, yTop - (r + 1) * bh + 0.006f, x0 + (c + 1) * bw - 0.004f, yTop - r * bh - 0.006f, new Color(0.78f, 0.62f, 0.3f), 40, _db.GetSprite("MiniGames/tile_gold"));
                _letterBtns.Add(b);
            }
        }

        private void RefreshBoard()
        {
            for (int i = 0; i < _letterBtns.Count; i++)
            {
                _letterBtns[i].GetComponentInChildren<Text>().text = _letters[i].ToString();
                bool sel = _chain.Contains(i);
                _letterBtns[i].GetComponent<Image>().color = sel ? new Color(0.6f, 0.85f, 1f) : Color.white;
            }
            _wordText.text = new string(_chain.Select(i => _letters[i]).ToArray());
            _scoreText.text = $"SCORE {_score}";
        }

        private bool Adjacent(int a, int b) => Mathf.Abs(a / _cols - b / _cols) <= 1 && Mathf.Abs(a % _cols - b % _cols) <= 1;

        private void OnTimedTap(int i)
        {
            if (_over) return;
            int at = _chain.IndexOf(i);
            if (at >= 0) { if (at == _chain.Count - 1) _chain.RemoveAt(at); else _audio.PlaySfx("buzzer", 0.5f); }
            else if (_mode == Mode.LinkNSpell && _chain.Count > 0 && !Adjacent(_chain[_chain.Count - 1], i)) { _audio.PlaySfx("buzzer", 0.5f); return; }
            else { _chain.Add(i); _audio.PlaySfxPitched("tile_select", 0.9f + _chain.Count * 0.06f, 0.8f); }
            RefreshBoard();
        }

        private void TimedSubmit()
        {
            if (_over) return;
            string w = new string(_chain.Select(i => _letters[i]).ToArray());
            if (!_dict.IsValidWord(w)) { _audio.PlaySfx("buzzer", 0.8f); _status.text = w.Length < 3 ? "Words need 3+ letters." : $"'{w}' is not in the dictionary."; return; }
            int pts = w.Length * w.Length * (w.Any(ch => "JQXZKV".IndexOf(ch) >= 0) ? 2 : 1);
            _score += pts;
            _timeLeft = Mathf.Min(_timeTotal, _timeLeft + 2f);
            _status.text = $"{w}!  +{pts}";
            _audio.PlaySfx(w.Length >= 6 ? "crowdcheer" : "XPGain4", 0.8f);
            foreach (int i in _chain) _letters[i] = RandomLetter();
            _chain.Clear();
            // keep the board playable: guarantee at least two vowels
            if (_letters.Count(ch => "AEIOU".IndexOf(ch) >= 0) < 3) _letters[_rng.Next(_letters.Count)] = 'E';
            RefreshBoard();
        }

        // ---------------------------------------------------------------- tiny UI helpers
        private GameObject Panel(string name, Transform parent, Color color, Sprite sprite = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color; if (sprite != null) { img.sprite = sprite; img.color = sprite != null && color.a < 0.01f ? Color.white : color; }
            return go;
        }

        private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        private static void Rect(RectTransform r, float x0, float y0, float x1, float y1) { r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = r.offsetMax = Vector2.zero; }

        private Text Label(Transform parent, string text, int size, Color color, float x0, float y0, float x1, float y1)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _font; t.fontSize = size; t.color = color; t.text = text; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.resizeTextForBestFit = true; t.resizeTextMinSize = 10; t.resizeTextMaxSize = size;
            var ol = go.AddComponent<Outline>(); ol.effectColor = Color.black;
            Rect(t.rectTransform, x0, y0, x1, y1);
            return t;
        }

        private Button Btn(Transform parent, string label, UnityEngine.Events.UnityAction act, float x0, float y0, float x1, float y1, Color color, int size = 24, Sprite sprite = null)
        {
            var go = Panel("Btn_" + label.Split('\n')[0], parent, sprite != null ? Color.white : color, sprite);
            Rect(go.GetComponent<RectTransform>(), x0, y0, x1, y1);
            var b = go.AddComponent<Button>();
            b.onClick.AddListener(act);
            var t = Label(go.transform, label, size, Color.white, 0.04f, 0.04f, 0.96f, 0.96f);
            t.fontStyle = FontStyle.Bold;
            return b;
        }
    }
}
