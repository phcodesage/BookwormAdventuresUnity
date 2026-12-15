using System;
using System.Collections.Generic;
using UnityEngine;
using BookwormAdventures.Core;

namespace BookwormAdventures.Unity
{
    [Serializable]
    public class ThemedWordListsData
    {
        public string[] colors;
        public string[] metals;
        public string[] mammals;
        public string[] ancient;
        public string[] bone;
        public string[] fire;
        public string[] bigcats;
        public string[] fruitsandvegs;
    }

    [Serializable]
    public class CreatureBanterEntry
    {
        public string id;
        public string[] lines;
        public string lore;
    }

    [Serializable]
    public class CreatureBanterDatabase
    {
        public CreatureBanterEntry[] entries;
    }

    /// <summary>
    /// Loads reverse-engineered JSON databases, 167k word dictionary, multi-frame PopCap .pam
    /// animation sheets (Lex + all 155 enemies), 30 composite Chapter Arenas, UI sprites, and 164 audio clips.
    /// </summary>
    public class GameDatabase
    {
        public GameConstantsData Constants { get; private set; }
        public WordDictionary Dictionary { get; private set; }
        public BookDatabase Books { get; private set; }
        public CreatureDatabase Creatures { get; private set; }
        public TreasureDatabase Treasures { get; private set; }
        public StoryDialogSequence[] AllStoryDialogs { get; private set; } = new StoryDialogSequence[0];

        private readonly Dictionary<string, Sprite> _spriteCache = new Dictionary<string, Sprite>();
        private readonly Dictionary<string, AudioClip> _audioCache = new Dictionary<string, AudioClip>();
        private readonly Dictionary<string, Font> _fontCache = new Dictionary<string, Font>();
        private readonly Dictionary<string, CharacterAnimData> _animMetaById = new Dictionary<string, CharacterAnimData>();
        private readonly Dictionary<string, Sprite[]> _animFramesCache = new Dictionary<string, Sprite[]>();
        private readonly Dictionary<string, StoryDialogSequence> _storyDialogsById = new Dictionary<string, StoryDialogSequence>();
        private readonly Dictionary<string, string[]> _creatureBanterById = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _creatureLoreById = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public void LoadAll()
        {
            Constants = GameConstantsData.CreateDefault();

            Dictionary = new WordDictionary();
            var dictAsset = Resources.Load<TextAsset>("Data/dictionary");
            if (dictAsset != null)
                Dictionary.LoadFromText(dictAsset.text);

            var wlAsset = Resources.Load<TextAsset>("Data/wordlists");
            if (wlAsset != null)
            {
                var wl = JsonUtility.FromJson<ThemedWordListsData>(wlAsset.text);
                if (wl != null) Dictionary.LoadThemedWordLists(wl.colors, wl.metals, wl.mammals, wl.ancient, wl.bone, wl.fire, wl.bigcats, wl.fruitsandvegs);
            }

            var booksAsset = Resources.Load<TextAsset>("Data/books");
            Books = booksAsset != null ? JsonUtility.FromJson<BookDatabase>(booksAsset.text) : new BookDatabase { books = new BookData[0] };

            var creaturesAsset = Resources.Load<TextAsset>("Data/creatures");
            Creatures = creaturesAsset != null ? JsonUtility.FromJson<CreatureDatabase>(creaturesAsset.text) : new CreatureDatabase { creatures = new CreatureData[0] };

            var treasuresAsset = Resources.Load<TextAsset>("Data/treasures");
            Treasures = treasuresAsset != null ? JsonUtility.FromJson<TreasureDatabase>(treasuresAsset.text) : new TreasureDatabase { treasures = new TreasureData[0] };

            var animAsset = Resources.Load<TextAsset>("Data/anim_manifest");
            _animMetaById.Clear();
            if (animAsset != null)
            {
                var manifest = JsonUtility.FromJson<AnimManifestDatabase>(animAsset.text);
                if (manifest?.characters != null)
                {
                    foreach (var ch in manifest.characters)
                        _animMetaById[ch.id] = ch;
                }
            }

            var storyAsset = Resources.Load<TextAsset>("Data/story_dialogs");
            _storyDialogsById.Clear();
            AllStoryDialogs = new StoryDialogSequence[0];
            if (storyAsset != null)
            {
                var storyDb = JsonUtility.FromJson<StoryDialogDatabase>(storyAsset.text);
                if (storyDb?.dialogs != null)
                {
                    AllStoryDialogs = storyDb.dialogs;
                    foreach (var d in storyDb.dialogs)
                        if (!string.IsNullOrEmpty(d.id)) _storyDialogsById[d.id] = d;
                }
            }

            var banterAsset = Resources.Load<TextAsset>("Data/creature_banter");
            _creatureBanterById.Clear();
            _creatureLoreById.Clear();
            if (banterAsset != null)
            {
                var bdb = JsonUtility.FromJson<CreatureBanterDatabase>(banterAsset.text);
                if (bdb?.entries != null)
                {
                    foreach (var e in bdb.entries)
                    {
                        if (string.IsNullOrEmpty(e.id)) continue;
                        if (e.lines != null && e.lines.Length > 0)
                            _creatureBanterById[e.id] = e.lines;
                        if (!string.IsNullOrEmpty(e.lore))
                            _creatureLoreById[e.id] = e.lore;
                    }
                }
            }

            Debug.Log($"[GameDatabase] Loaded {Dictionary.Count} words, {Books.books.Length} books, {Creatures.creatures.Length} creatures, {Treasures.treasures.Length} treasures, {_animMetaById.Count} animated sheets, {_storyDialogsById.Count} story dialogs, {_creatureBanterById.Count} banter sets.");
        }

        public string GetCreatureBanter(string creatureId, int index = 0)
        {
            if (string.IsNullOrEmpty(creatureId) || !_creatureBanterById.TryGetValue(creatureId, out var lines) || lines.Length == 0)
                return null;
            return lines[Mathf.Clamp(index, 0, lines.Length - 1)];
        }

        public string GetRandomCreatureBanter(string creatureId)
        {
            if (string.IsNullOrEmpty(creatureId) || !_creatureBanterById.TryGetValue(creatureId, out var lines) || lines.Length == 0)
                return null;
            return lines[UnityEngine.Random.Range(0, lines.Length)];
        }

        public string GetCreatureLore(string creatureId)
        {
            if (string.IsNullOrEmpty(creatureId)) return null;
            return _creatureLoreById.TryGetValue(creatureId, out var lore) ? lore : null;
        }

        public CharacterAnimData GetAnimMeta(string charId)
        {
            if (string.IsNullOrEmpty(charId)) return null;
            return _animMetaById.TryGetValue(charId, out var meta) ? meta : null;
        }

        public Sprite[] GetSlicedSheetFrames(string sheetName, int totalFrames)
        {
            if (string.IsNullOrEmpty(sheetName) || totalFrames <= 0)
                return null;

            if (_animFramesCache.TryGetValue(sheetName, out var cached))
                return cached;

            var tex = Resources.Load<Texture2D>($"Sprites/AnimSheets/{sheetName}_sheet");
            if (tex == null)
                return null;

            float fw = tex.width / (float)totalFrames;
            float fh = tex.height;
            var arr = new Sprite[totalFrames];
            for (int i = 0; i < totalFrames; i++)
            {
                var rect = new Rect(i * fw, 0f, fw, fh);
                arr[i] = Sprite.Create(tex, rect, new Vector2(0.5f, 0.5f), 100f);
            }
            _animFramesCache[sheetName] = arr;
            return arr;
        }

        public Sprite[] GetSlicedAnimFrames(string charId, out CharacterAnimData meta)
        {
            meta = null;
            if (string.IsNullOrEmpty(charId) || !_animMetaById.TryGetValue(charId, out meta))
                return null;
            return GetSlicedSheetFrames(charId, meta.totalFrames);
        }

        public Sprite GetSprite(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_spriteCache.TryGetValue(resourcePath, out var cached))
                return cached;

            var sp = Resources.Load<Sprite>("Sprites/" + resourcePath);
            if (sp == null)
            {
                var tex = Resources.Load<Texture2D>("Sprites/" + resourcePath);
                if (tex != null)
                    sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            }
            _spriteCache[resourcePath] = sp;
            return sp;
        }

        public Sprite GetArenaSprite(int bookIndex, int chapterIndex)
        {
            int b = Mathf.Clamp(bookIndex + 1, 1, 3);
            int c = Mathf.Clamp(chapterIndex + 1, 1, 10);
            return GetSprite($"AssembledArenas/Arena_B{b}_C{c}")
                ?? GetSprite("Arenas/Book1/Sky");
        }

        public Sprite GetBookMapSprite(int bookIndex)
        {
            return GetSprite($"Books/Book{bookIndex + 1}/map");
        }

        public Sprite GetBookBannerSprite(int bookIndex)
        {
            return GetSprite($"Books/Book{bookIndex + 1}/mapscreen_banner");
        }

        public Sprite GetChapterIconSprite(int bookIndex, int chapterIndex)
        {
            int b = Mathf.Clamp(bookIndex + 1, 1, 3);
            int c = Mathf.Clamp(chapterIndex + 1, 1, 10);
            return GetSprite($"Books/Book{b}/icon{c}");
        }

        public Sprite GetMiniMapSprite(int bookIndex, int chapterIndex)
        {
            int b = Mathf.Clamp(bookIndex + 1, 1, 3);
            int c = Mathf.Clamp(chapterIndex + 1, 1, 10);
            return GetSprite($"Books/Book{b}/minimap_{b}-{c}");
        }

        public Sprite GetMiniMapLexIcon()
        {
            return GetSprite("Sliced/minimap_lex") ?? GetLexPose("idle");
        }

        public Sprite GetMiniMapBossIcon(int bookIndex, int chapterIndex)
        {
            int b = Mathf.Clamp(bookIndex, 0, 2);
            int c = Mathf.Clamp(chapterIndex, 0, 9);
            return GetSprite($"Sliced/minimap_boss_{b}_{c}");
        }

        public StoryDialogSequence GetStoryDialog(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return _storyDialogsById.TryGetValue(id, out var seq) ? seq : null;
        }

        public Sprite GetStoryPortrait(string portraitName)
        {
            if (string.IsNullOrEmpty(portraitName)) return null;
            return GetSprite($"Story/{portraitName}");
        }

        public Sprite GetLexPose(string pose = "idle")
        {
            return GetSprite($"AssembledCharacters/Lex_{pose}")
                ?? GetSprite("AssembledCharacters/Lex_idle");
        }

        public Sprite GetEnemySprite(CreatureData creature)
        {
            if (creature == null) return null;
            return GetSprite($"AssembledCharacters/{creature.id}")
                ?? GetSprite("Board/gravestone");
        }

        public Sprite GetTreasureSprite(int index)
        {
            int book = (index / 10) + 1;
            int slot = (index % 10) + 1;
            return GetSprite($"Treasures/treasure_{book}-{slot}_sml");
        }

        public AudioClip GetAudio(string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return null;
            if (_audioCache.TryGetValue(clipName, out var cached))
                return cached;
            var clip = Resources.Load<AudioClip>("Audio/" + clipName);
            _audioCache[clipName] = clip;
            return clip;
        }

        public Font GetFont(string fontName)
        {
            if (string.IsNullOrEmpty(fontName)) return null;
            if (_fontCache.TryGetValue(fontName, out var cached))
                return cached;
            var f = Resources.Load<Font>("Fonts/" + fontName);
            _fontCache[fontName] = f;
            return f;
        }
    }
}
