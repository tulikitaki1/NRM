using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using Celeste.Mod;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace NRM
{
    /// <summary>
    /// Conjunto completo de teclas configurables de la rueda NRM.
    /// </summary>
    public sealed class NrmKeyBindings
    {
        public Keys[] OpenKeys { get; }
        public Keys[] CancelKeys { get; }
        public Keys[] NavUpKeys { get; }
        public Keys[] NavDownKeys { get; }
        public Keys[] NavLeftKeys { get; }
        public Keys[] NavRightKeys { get; }
        public Keys[] PrevPageKeys { get; }
        public Keys[] NextPageKeys { get; }
        public Keys[] SpamEmoteKeys { get; }
        public Keys[] RainbowEmoteKeys { get; }

        public NrmKeyBindings(
            Keys[] openKeys,
            Keys[] cancelKeys,
            Keys[] navUpKeys,
            Keys[] navDownKeys,
            Keys[] navLeftKeys,
            Keys[] navRightKeys,
            Keys[] prevPageKeys,
            Keys[] nextPageKeys)
            : this(
                openKeys,
                cancelKeys,
                navUpKeys,
                navDownKeys,
                navLeftKeys,
                navRightKeys,
                prevPageKeys,
                nextPageKeys,
                NrmEmoteConfig.DefaultSpamEmoteKeys,
                NrmEmoteConfig.DefaultRainbowEmoteKeys)
        {
        }

        public NrmKeyBindings(
            Keys[] openKeys,
            Keys[] cancelKeys,
            Keys[] navUpKeys,
            Keys[] navDownKeys,
            Keys[] navLeftKeys,
            Keys[] navRightKeys,
            Keys[] prevPageKeys,
            Keys[] nextPageKeys,
            Keys[] spamEmoteKeys,
            Keys[] rainbowEmoteKeys)
        {
            OpenKeys = CloneOrDefault(openKeys, NrmEmoteConfig.DefaultOpenKeys);
            CancelKeys = CloneOrDefault(cancelKeys, NrmEmoteConfig.DefaultCancelKeys);
            NavUpKeys = CloneOrDefault(navUpKeys, NrmEmoteConfig.DefaultNavUpKeys);
            NavDownKeys = CloneOrDefault(navDownKeys, NrmEmoteConfig.DefaultNavDownKeys);
            NavLeftKeys = CloneOrDefault(navLeftKeys, NrmEmoteConfig.DefaultNavLeftKeys);
            NavRightKeys = CloneOrDefault(navRightKeys, NrmEmoteConfig.DefaultNavRightKeys);
            PrevPageKeys = CloneOrDefault(prevPageKeys, NrmEmoteConfig.DefaultPrevPageKeys);
            NextPageKeys = CloneOrDefault(nextPageKeys, NrmEmoteConfig.DefaultNextPageKeys);
            SpamEmoteKeys = CloneOrDefault(spamEmoteKeys, NrmEmoteConfig.DefaultSpamEmoteKeys);
            RainbowEmoteKeys = CloneAllowEmpty(rainbowEmoteKeys);
        }

        /// <summary>
        /// Crea una copia con todas las teclas predeterminadas.
        /// </summary>
        public static NrmKeyBindings CreateDefaults()
        {
            return new NrmKeyBindings(
                NrmEmoteConfig.DefaultOpenKeys,
                NrmEmoteConfig.DefaultCancelKeys,
                NrmEmoteConfig.DefaultNavUpKeys,
                NrmEmoteConfig.DefaultNavDownKeys,
                NrmEmoteConfig.DefaultNavLeftKeys,
                NrmEmoteConfig.DefaultNavRightKeys,
                NrmEmoteConfig.DefaultPrevPageKeys,
                NrmEmoteConfig.DefaultNextPageKeys,
                NrmEmoteConfig.DefaultSpamEmoteKeys,
                NrmEmoteConfig.DefaultRainbowEmoteKeys);
        }

        private static Keys[] CloneOrDefault(Keys[] source, Keys[] fallback)
        {
            return source != null && source.Length > 0 ? (Keys[])source.Clone() : (Keys[])fallback.Clone();
        }

        private static Keys[] CloneAllowEmpty(Keys[] source)
        {
            return source != null && source.Length > 0 ? (Keys[])source.Clone() : Array.Empty<Keys>();
        }
    }

    /// <summary>
    /// Categoría de emotes disponibles en el catálogo integrado de NRM.
    /// </summary>
    public sealed class NrmCatalogCategory
    {
        public string Name { get; }
        public string[] Emotes { get; }

        public NrmCatalogCategory(string name, string[] emotes)
        {
            Name = name;
            Emotes = emotes;
        }
    }

    /// <summary>
    /// Color predefinido disponible para emotes de texto en NRM.
    /// </summary>
    public sealed class NrmTextColorOption
    {
        public string NameEs { get; }
        public string NameEn { get; }
        public string Hex { get; }
        public Color Color { get; }

        public NrmTextColorOption(string nameEs, string nameEn, string hex, Color color)
        {
            NameEs = nameEs;
            NameEn = nameEn;
            Hex = hex;
            Color = color;
        }
    }

    /// <summary>
    /// Resultado de analizar un archivo emotes.txt (emotes, pestañas explícitas y teclas configuradas).
    /// </summary>
    public sealed class NrmParsedConfig
    {
        public string[] Emotes { get; }
        public string[][] Pages { get; }
        public bool HasExplicitPages { get; }
        public Keys[] OpenKeys { get; }
        public Keys[] CancelKeys { get; }
        public Keys[] NavUpKeys { get; }
        public Keys[] NavDownKeys { get; }
        public Keys[] NavLeftKeys { get; }
        public Keys[] NavRightKeys { get; }
        public Keys[] PrevPageKeys { get; }
        public Keys[] NextPageKeys { get; }
        public Keys[] SpamEmoteKeys { get; }
        public Keys[] RainbowEmoteKeys { get; }
        public bool HasExplicitOpenKeys { get; }
        public bool HasExplicitCancelKeys { get; }
        public string[] Warnings { get; }

        public NrmParsedConfig(
            string[] emotes,
            Keys[] openKeys,
            Keys[] cancelKeys,
            Keys[] navUpKeys,
            Keys[] navDownKeys,
            Keys[] navLeftKeys,
            Keys[] navRightKeys,
            Keys[] prevPageKeys,
            Keys[] nextPageKeys,
            Keys[] spamEmoteKeys,
            Keys[] rainbowEmoteKeys,
            bool hasExplicitOpenKeys,
            bool hasExplicitCancelKeys,
            string[] warnings)
            : this(
                emotes,
                Array.Empty<string[]>(),
                false,
                openKeys,
                cancelKeys,
                navUpKeys,
                navDownKeys,
                navLeftKeys,
                navRightKeys,
                prevPageKeys,
                nextPageKeys,
                spamEmoteKeys,
                rainbowEmoteKeys,
                hasExplicitOpenKeys,
                hasExplicitCancelKeys,
                warnings)
        {
        }

        public NrmParsedConfig(
            string[] emotes,
            string[][] pages,
            bool hasExplicitPages,
            Keys[] openKeys,
            Keys[] cancelKeys,
            Keys[] navUpKeys,
            Keys[] navDownKeys,
            Keys[] navLeftKeys,
            Keys[] navRightKeys,
            Keys[] prevPageKeys,
            Keys[] nextPageKeys,
            Keys[] spamEmoteKeys,
            Keys[] rainbowEmoteKeys,
            bool hasExplicitOpenKeys,
            bool hasExplicitCancelKeys,
            string[] warnings)
        {
            Emotes = emotes;
            Pages = pages ?? Array.Empty<string[]>();
            HasExplicitPages = hasExplicitPages;
            OpenKeys = openKeys;
            CancelKeys = cancelKeys;
            NavUpKeys = navUpKeys;
            NavDownKeys = navDownKeys;
            NavLeftKeys = navLeftKeys;
            NavRightKeys = navRightKeys;
            PrevPageKeys = prevPageKeys;
            NextPageKeys = nextPageKeys;
            SpamEmoteKeys = spamEmoteKeys;
            RainbowEmoteKeys = rainbowEmoteKeys;
            HasExplicitOpenKeys = hasExplicitOpenKeys;
            HasExplicitCancelKeys = hasExplicitCancelKeys;
            Warnings = warnings;
        }
    }

    /// <summary>
    /// Gestiona la carga, el parseo, las teclas configurables, la paginación y la recarga en caliente desde emotes.txt.
    /// </summary>
    public sealed class NrmEmoteConfig
    {
        private sealed class DirectiveSpec
        {
            public readonly int Slot;
            public readonly string CanonicalName;
            public readonly Keys[] DefaultKeys;
            public readonly bool AllowEmpty;
            public readonly HashSet<string> Aliases;

            public DirectiveSpec(int slot, string canonicalName, Keys[] defaultKeys, bool allowEmpty, params string[] aliases)
            {
                Slot = slot;
                CanonicalName = canonicalName;
                DefaultKeys = defaultKeys;
                AllowEmpty = allowEmpty;
                Aliases = new HashSet<string>(aliases, StringComparer.OrdinalIgnoreCase);
            }
        }

        private const int SlotOpen = 0;
        private const int SlotCancel = 1;
        private const int SlotNavUp = 2;
        private const int SlotNavDown = 3;
        private const int SlotNavLeft = 4;
        private const int SlotNavRight = 5;
        private const int SlotPrevPage = 6;
        private const int SlotNextPage = 7;
        private const int SlotSpamEmote = 8;
        private const int SlotRainbowEmotes = 9;
        private const int SlotCount = 10;

        public const int PageSize = 8;
        public const int MaxEmotes = 256;
        public const int MaxPages = 32;
        public const int MaxCustomTextEmoteLength = 40;
        public const int CurrentEmoteCatalogVersion = 5;
        public static readonly int[] SupportedPageSizes = { 8, 12, 16 };

        public static readonly NrmTextColorOption[] TextColorPalette =
        {
            new NrmTextColorOption("Blanco", "White", "FFFFFF", new Color(255, 255, 255)),
            new NrmTextColorOption("Rojo", "Red", "FF5555", new Color(255, 85, 85)),
            new NrmTextColorOption("Rosa", "Pink", "FF6EC7", new Color(255, 110, 199)),
            new NrmTextColorOption("Naranja", "Orange", "FF9F43", new Color(255, 159, 67)),
            new NrmTextColorOption("Dorado", "Gold", "FFD93D", new Color(255, 217, 61)),
            new NrmTextColorOption("Amarillo", "Yellow", "FCFF59", new Color(252, 255, 89)),
            new NrmTextColorOption("Lima", "Lime", "84FF54", new Color(132, 255, 84)),
            new NrmTextColorOption("Verde", "Green", "2ECC71", new Color(46, 204, 113)),
            new NrmTextColorOption("Menta", "Mint", "34D399", new Color(52, 211, 153)),
            new NrmTextColorOption("Cian", "Cyan", "38BDF8", new Color(56, 189, 248)),
            new NrmTextColorOption("Celeste", "Sky Blue", "67E8F9", new Color(103, 232, 249)),
            new NrmTextColorOption("Azul", "Blue", "60A5FA", new Color(96, 165, 250)),
            new NrmTextColorOption("Índigo", "Indigo", "818CF8", new Color(129, 140, 248)),
            new NrmTextColorOption("Morado", "Purple", "C084FC", new Color(192, 132, 252)),
            new NrmTextColorOption("Magenta", "Magenta", "E879F9", new Color(232, 121, 249)),
            new NrmTextColorOption("Coral", "Coral", "FB7185", new Color(251, 113, 133))
        };
        private const string LogTag = "NRM";
        private static readonly TimeSpan HotReloadInterval = TimeSpan.FromSeconds(1);

        private static readonly Dictionary<string, string> UnsafeEmoteReplacements =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["p:granny/creepA"] = "p:granny/creepA04 granny/creepA05 granny/creepA06 granny/creepA07 granny/creepA08 granny/creepA00 END",
                ["p:granny/creepB"] = "p:granny/creepB04 granny/creepB05 granny/creepB06 granny/creepB07 granny/creepB08 granny/creepB00 END",
                ["p:hug"] = "p:hug1 hug2 END",
                ["p:final"] = "p:final1 final2 final3 final4 final5 END",
                ["i:pico"] = "i:pico8"
            };

        public static readonly Keys[] DefaultOpenKeys = { Keys.W, Keys.LeftShift, Keys.RightShift };
        public static readonly Keys[] DefaultCancelKeys = { Keys.X, Keys.S };
        public static readonly Keys[] DefaultNavUpKeys = { Keys.Up };
        public static readonly Keys[] DefaultNavDownKeys = { Keys.Down };
        public static readonly Keys[] DefaultNavLeftKeys = { Keys.Left };
        public static readonly Keys[] DefaultNavRightKeys = { Keys.Right };
        public static readonly Keys[] DefaultPrevPageKeys = { Keys.Q };
        public static readonly Keys[] DefaultNextPageKeys = { Keys.E };
        public static readonly Keys[] DefaultSpamEmoteKeys = { Keys.F };
        public static readonly Keys[] DefaultRainbowEmoteKeys = Array.Empty<Keys>();

        public static readonly string[] DefaultEmotes =
        {
            // Base existente
            "i:collectables/heartgem/0/spin",
            "i:collectables/strawberry",
            "Hi!",
            "Too slow!",
            "GG",
            "Almost",
            "p:madeline/normal04",
            "p:ghost/scoff03",
            "p:theo/yolo03 theo/yolo02 theo/yolo01 theo/yolo02 END",
            "p:granny/laugh",
            "p:theo/wtf",
            "p:theo/nailedit",
            "p:madeline/panic",
            "p:madeline/deadpan",
            "p:madeline/togetherZoom",
            "p:oshiro/lostcontrol",
            "i:collectables/goldberry",
            "g:collectables/moonBerry/normal",
            "g:collectables/strawberry/wings",
            "i:collectables/heartgem/2/spin",
            "i:collectables/skullGold",
            "g:objects/puffer/idle",
            "g:objects/glider/idle",
            "g:objects/crushblock/idle_face",

            // Retratos faltantes: Madeline
            "p:madeline/angry",
            "p:madeline/determined",
            "p:madeline/distracted",
            "p:madeline/peaceful",
            "p:madeline/sad",
            "p:madeline/sadder",
            "p:madeline/surprised",
            "p:madeline/together",
            "p:madeline/upset",

            // Retratos faltantes: Badeline (Ghost)
            "p:ghost/normal",
            "p:ghost/angry",
            "p:ghost/angryAlt",
            "p:ghost/concerned",
            "p:ghost/freakA",
            "p:ghost/freakB",
            "p:ghost/freakC",
            "p:ghost/sad",
            "p:ghost/serious",
            "p:ghost/sigh",
            "p:ghost/upset",
            "p:ghost/worried",
            "p:ghost/worriedAlt",
            "p:ghost/yell",

            // Retratos faltantes: Theo
            "p:theo/normal",
            "p:theo/excited",
            "p:theo/serious",
            "p:theo/thinking",
            "p:theo/worried",

            // Retratos faltantes: Granny
            "p:granny/normal",
            "p:granny/mock",
            "p:granny/creepA04 granny/creepA05 granny/creepA06 granny/creepA07 granny/creepA08 granny/creepA00 END",
            "p:granny/creepB04 granny/creepB05 granny/creepB06 granny/creepB07 granny/creepB08 granny/creepB00 END",

            // Retratos faltantes: Oshiro
            "p:oshiro/normal",
            "p:oshiro/drama",
            "p:oshiro/nervous",
            "p:oshiro/serious",
            "p:oshiro/sidehappy",
            "p:oshiro/sidesuspicious",
            "p:oshiro/sideworried",
            "p:oshiro/worried",

            // Retratos faltantes: Mom & Ex
            "p:mom/normal",
            "p:mom/concerned",
            "p:exph/normal",

            // Retratos faltantes: Escenas y Selfies
            "p:selfie",
            "p:selfieCampfire",
            "p:selfieGondola",
            "p:hug1 hug2 END",
            "p:final1 final2 final3 final4 final5 END",

            // Iconos GUI faltantes
            "i:collectables/heartgem/1/spin",
            "i:collectables/heartgem/3/FakeHeart",
            "i:collectables/cassette",
            "i:collectables/dashes",
            "i:collectables/skullBlue",
            "i:collectables/skullRed",
            "i:feather/feather",
            "i:assistmode",
            "i:cs_variantmode",
            "i:pico8",
            "i:save/saveIcon",
            "i:emoji/celestenet_idle",
            "i:emoji/celestenet_warning",
            "i:emoji/celestenet_debugmap",

            // Sprites de Gameplay icónicos: Coleccionables y Gemas
            "g:collectables/strawberry/seed",
            "g:collectables/goldberry/idle",
            "g:collectables/goldberry/wings",
            "g:collectables/ghostberry/idle",
            "g:collectables/ghostberry/wings",
            "g:collectables/ghostgoldberry/idle",
            "g:collectables/ghostgoldberry/wings",
            "g:collectables/moonBerry/ghost",
            "g:collectables/cassette/idle",
            "g:collectables/key/idle",
            "g:collectables/summitgems/0/gem",
            "g:collectables/summitgems/1/gem",
            "g:collectables/summitgems/2/gem",
            "g:collectables/summitgems/3/gem",
            "g:collectables/summitgems/4/gem",
            "g:collectables/summitgems/5/gem",

            // Sprites de Gameplay icónicos: Personajes y Criaturas
            "g:characters/bird/fly",
            "g:characters/bird/HoverStressed",
            "g:characters/theoCrystal/idle",
            "g:characters/oldlady/laugh",
            "g:characters/oshiro/boss",
            "g:characters/badeline/laugh",
            "g:characters/badeline/orb",
            "g:characters/monsters/predator",

            // Sprites de Gameplay icónicos: Objetos
            "g:objects/puffer/alert",
            "g:objects/puffer/explode",
            "g:objects/glider/death",
            "g:objects/crushblock/hurt",
            "g:objects/flyFeather/idle",
            "g:objects/refill/idle",
            "g:objects/refillTwo/idle",
            "g:objects/booster/booster",
            "g:objects/booster/boosterRed",
            "g:objects/Bumper/Idle",
            "g:objects/Bumper/Evil",
            "g:objects/campfire/fire",
            "g:objects/touchswitch/icon",
            "g:objects/heartdoor/icon",
            "g:objects/kevinspc/pc"
        };

        /// <summary>
        /// Rueda inicial limpia (1 pestaña de 8 emotes) para usuarios nuevos o reinicio base;
        /// el resto se añade al gusto desde el Editor de Rueda y Catálogo.
        /// </summary>
        public static readonly string[] StarterEmotes =
        {
            "i:collectables/heartgem/0/spin",
            "i:collectables/strawberry",
            "Hi!",
            "GG",
            "p:madeline/normal04",
            "p:ghost/scoff03",
            "p:theo/yolo03 theo/yolo02 theo/yolo01 theo/yolo02 END",
            "p:granny/laugh"
        };

        public static readonly NrmCatalogCategory[] CatalogCategories =
        {
            new NrmCatalogCategory("Clásicos", new[]
            {
                "i:collectables/heartgem/0/spin",
                "i:collectables/strawberry",
                "Hi!",
                "Too slow!",
                "GG",
                "Almost",
                "p:madeline/normal04",
                "p:ghost/scoff03",
                "p:theo/yolo03 theo/yolo02 theo/yolo01 theo/yolo02 END",
                "p:granny/laugh",
                "p:theo/wtf",
                "p:theo/nailedit"
            }),
            new NrmCatalogCategory("Madeline", new[]
            {
                "p:madeline/normal04",
                "p:madeline/angry",
                "p:madeline/determined",
                "p:madeline/distracted",
                "p:madeline/panic",
                "p:madeline/deadpan",
                "p:madeline/peaceful",
                "p:madeline/sad",
                "p:madeline/sadder",
                "p:madeline/surprised",
                "p:madeline/together",
                "p:madeline/togetherZoom",
                "p:madeline/upset"
            }),
            new NrmCatalogCategory("Badeline", new[]
            {
                "p:ghost/scoff03",
                "p:ghost/normal",
                "p:ghost/angry",
                "p:ghost/angryAlt",
                "p:ghost/concerned",
                "p:ghost/freakA",
                "p:ghost/freakB",
                "p:ghost/freakC",
                "p:ghost/sad",
                "p:ghost/serious",
                "p:ghost/sigh",
                "p:ghost/upset",
                "p:ghost/worried",
                "p:ghost/worriedAlt",
                "p:ghost/yell"
            }),
            new NrmCatalogCategory("Theo", new[]
            {
                "p:theo/yolo03 theo/yolo02 theo/yolo01 theo/yolo02 END",
                "p:theo/wtf",
                "p:theo/nailedit",
                "p:theo/normal",
                "p:theo/excited",
                "p:theo/serious",
                "p:theo/thinking",
                "p:theo/worried"
            }),
            new NrmCatalogCategory("Granny", new[]
            {
                "p:granny/laugh",
                "p:granny/normal",
                "p:granny/mock",
                "p:granny/creepA04 granny/creepA05 granny/creepA06 granny/creepA07 granny/creepA08 granny/creepA00 END",
                "p:granny/creepB04 granny/creepB05 granny/creepB06 granny/creepB07 granny/creepB08 granny/creepB00 END"
            }),
            new NrmCatalogCategory("Oshiro y Otros", new[]
            {
                "p:oshiro/lostcontrol",
                "p:oshiro/normal",
                "p:oshiro/drama",
                "p:oshiro/nervous",
                "p:oshiro/serious",
                "p:oshiro/sidehappy",
                "p:oshiro/sidesuspicious",
                "p:oshiro/sideworried",
                "p:oshiro/worried",
                "p:mom/normal",
                "p:mom/concerned",
                "p:exph/normal",
                "p:selfie",
                "p:selfieCampfire",
                "p:selfieGondola",
                "p:hug1 hug2 END",
                "p:final1 final2 final3 final4 final5 END"
            }),
            new NrmCatalogCategory("Coleccionables", new[]
            {
                "i:collectables/heartgem/0/spin",
                "i:collectables/heartgem/1/spin",
                "i:collectables/heartgem/2/spin",
                "i:collectables/heartgem/3/FakeHeart",
                "i:collectables/strawberry",
                "i:collectables/goldberry",
                "i:collectables/cassette",
                "i:collectables/dashes",
                "i:collectables/skullBlue",
                "i:collectables/skullRed",
                "i:collectables/skullGold",
                "i:feather/feather",
                "i:assistmode",
                "i:cs_variantmode",
                "i:pico8",
                "i:save/saveIcon",
                "i:emoji/celestenet_idle",
                "i:emoji/celestenet_warning",
                "i:emoji/celestenet_debugmap",
                "g:collectables/strawberry/wings",
                "g:collectables/strawberry/seed",
                "g:collectables/goldberry/idle",
                "g:collectables/goldberry/wings",
                "g:collectables/ghostberry/idle",
                "g:collectables/ghostberry/wings",
                "g:collectables/ghostgoldberry/idle",
                "g:collectables/ghostgoldberry/wings",
                "g:collectables/moonBerry/normal",
                "g:collectables/moonBerry/ghost",
                "g:collectables/cassette/idle",
                "g:collectables/key/idle",
                "g:collectables/summitgems/0/gem",
                "g:collectables/summitgems/1/gem",
                "g:collectables/summitgems/2/gem",
                "g:collectables/summitgems/3/gem",
                "g:collectables/summitgems/4/gem",
                "g:collectables/summitgems/5/gem"
            }),
            new NrmCatalogCategory("Personajes", new[]
            {
                "g:characters/bird/fly",
                "g:characters/bird/HoverStressed",
                "g:characters/theoCrystal/idle",
                "g:characters/oldlady/laugh",
                "g:characters/oshiro/boss",
                "g:characters/badeline/laugh",
                "g:characters/badeline/orb",
                "g:characters/monsters/predator"
            }),
            new NrmCatalogCategory("Objetos", new[]
            {
                "g:objects/puffer/idle",
                "g:objects/puffer/alert",
                "g:objects/puffer/explode",
                "g:objects/glider/idle",
                "g:objects/glider/death",
                "g:objects/crushblock/idle_face",
                "g:objects/crushblock/hurt",
                "g:objects/flyFeather/idle",
                "g:objects/refill/idle",
                "g:objects/refillTwo/idle",
                "g:objects/booster/booster",
                "g:objects/booster/boosterRed",
                "g:objects/Bumper/Idle",
                "g:objects/Bumper/Evil",
                "g:objects/campfire/fire",
                "g:objects/touchswitch/icon",
                "g:objects/heartdoor/icon",
                "g:objects/kevinspc/pc"
            })
        };

        private static readonly HashSet<string> OpenKeyDirectives = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "@tecla_abrir",
            "@tecla_activar",
            "@tecla_rueda",
            "@abrir",
            "@activar",
            "@open_key",
            "@wheel_key"
        };

        private static readonly HashSet<string> CancelKeyDirectives = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "@tecla_cancelar",
            "@teclas_cancelar",
            "@cancelar",
            "@cancel_key",
            "@cancel_keys"
        };

        private static readonly HashSet<string> NavUpKeyDirectives = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "@tecla_arriba",
            "@rueda_arriba",
            "@arriba",
            "@nav_up",
            "@wheel_up",
            "@up_key"
        };

        private static readonly HashSet<string> NavDownKeyDirectives = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "@tecla_abajo",
            "@rueda_abajo",
            "@abajo",
            "@nav_down",
            "@wheel_down",
            "@down_key"
        };

        private static readonly HashSet<string> NavLeftKeyDirectives = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "@tecla_izquierda",
            "@rueda_izquierda",
            "@izquierda",
            "@nav_left",
            "@wheel_left",
            "@left_key"
        };

        private static readonly HashSet<string> NavRightKeyDirectives = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "@tecla_derecha",
            "@rueda_derecha",
            "@derecha",
            "@nav_right",
            "@wheel_right",
            "@right_key"
        };

        private static readonly HashSet<string> PrevPageKeyDirectives = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "@pestana_anterior",
            "@tecla_pestana_anterior",
            "@pestaña_anterior",
            "@tecla_pestaña_anterior",
            "@pagina_anterior",
            "@tecla_pagina_anterior",
            "@página_anterior",
            "@prev_tab",
            "@prev_page",
            "@prev_page_key"
        };

        private static readonly HashSet<string> NextPageKeyDirectives = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "@pestana_siguiente",
            "@tecla_pestana_siguiente",
            "@pestaña_siguiente",
            "@tecla_pestaña_siguiente",
            "@pagina_siguiente",
            "@tecla_pagina_siguiente",
            "@página_siguiente",
            "@next_tab",
            "@next_page",
            "@next_page_key"
        };

        private static readonly HashSet<string> SpamEmoteKeyDirectives = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "@tecla_spam",
            "@spam",
            "@tecla_usar",
            "@spam_key",
            "@use_emote_key"
        };

        private static readonly HashSet<string> RainbowEmoteKeyDirectives = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "@tecla_rainbow",
            "@rainbow",
            "@tecla_arcoiris",
            "@arcoiris",
            "@rainbow_key"
        };

        private static readonly DirectiveSpec[] DirectiveSpecs =
        {
            CreateSpec(SlotOpen, "@tecla_abrir", DefaultOpenKeys, false, OpenKeyDirectives),
            CreateSpec(SlotCancel, "@tecla_cancelar", DefaultCancelKeys, false, CancelKeyDirectives),
            CreateSpec(SlotNavUp, "@tecla_arriba", DefaultNavUpKeys, false, NavUpKeyDirectives),
            CreateSpec(SlotNavDown, "@tecla_abajo", DefaultNavDownKeys, false, NavDownKeyDirectives),
            CreateSpec(SlotNavLeft, "@tecla_izquierda", DefaultNavLeftKeys, false, NavLeftKeyDirectives),
            CreateSpec(SlotNavRight, "@tecla_derecha", DefaultNavRightKeys, false, NavRightKeyDirectives),
            CreateSpec(SlotPrevPage, "@pestana_anterior", DefaultPrevPageKeys, false, PrevPageKeyDirectives),
            CreateSpec(SlotNextPage, "@pestana_siguiente", DefaultNextPageKeys, false, NextPageKeyDirectives),
            CreateSpec(SlotSpamEmote, "@tecla_spam", DefaultSpamEmoteKeys, false, SpamEmoteKeyDirectives),
            CreateSpec(SlotRainbowEmotes, "@tecla_rainbow", DefaultRainbowEmoteKeys, true, RainbowEmoteKeyDirectives)
        };

        private static readonly char[] KeyListSeparators = { ',', ';', ' ', '\t' };

        private static readonly string DefaultTemplate =
            "# ==============================================================================\n" +
            "# NRM (Navi Rueda Mod) - Configuración de Teclas y Emotes\n" +
            "# ==============================================================================\n" +
            "# Dedicado para sol :3\n" +
            "#\n" +
            "# Teclas (puedes poner una o varias separadas por coma):\n" +
            "@tecla_abrir = W, Shift\n" +
            "@tecla_cancelar = X, S\n" +
            "@tecla_arriba = Up\n" +
            "@tecla_abajo = Down\n" +
            "@tecla_izquierda = Left\n" +
            "@tecla_derecha = Right\n" +
            "@pestana_anterior = Q\n" +
            "@pestana_siguiente = E\n" +
            "@tecla_spam = F\n" +
            "@tecla_rainbow = ninguna\n" +
            "#\n" +
            "# Cada línea no vacía (que no empiece con '#' ni '@') es un emote en la rueda.\n" +
            "# Usa '@pestana' en su propia línea para separar pestañas personalizadas.\n" +
            "# Orden horario empezando por la derecha (1..8). Puedes añadir/quitar emotes y pestañas en Mod Options.\n" +
            "# Si un emote empieza con '#' o '@', escríbelo como \\#texto o \\@texto.\n" +
            "# ==============================================================================\n\n" +
            string.Join("\n", StarterEmotes) + "\n";

        private EverestModuleMetadata _metadata;
        private string _diskConfigPath;
        private DateTime _lastWriteTimeUtc = DateTime.MinValue;
        private DateTime _lastCheckUtc = DateTime.MinValue;

        public string[] Emotes { get; private set; } = (string[])StarterEmotes.Clone();
        public string[][] Pages { get; private set; } = { (string[])StarterEmotes.Clone() };
        public bool HasExplicitPages { get; private set; } = true;
        public Keys[] OpenKeys { get; private set; } = (Keys[])DefaultOpenKeys.Clone();
        public Keys[] CancelKeys { get; private set; } = (Keys[])DefaultCancelKeys.Clone();
        public Keys[] NavUpKeys { get; private set; } = (Keys[])DefaultNavUpKeys.Clone();
        public Keys[] NavDownKeys { get; private set; } = (Keys[])DefaultNavDownKeys.Clone();
        public Keys[] NavLeftKeys { get; private set; } = (Keys[])DefaultNavLeftKeys.Clone();
        public Keys[] NavRightKeys { get; private set; } = (Keys[])DefaultNavRightKeys.Clone();
        public Keys[] PrevPageKeys { get; private set; } = (Keys[])DefaultPrevPageKeys.Clone();
        public Keys[] NextPageKeys { get; private set; } = (Keys[])DefaultNextPageKeys.Clone();
        public Keys[] SpamEmoteKeys { get; private set; } = (Keys[])DefaultSpamEmoteKeys.Clone();
        public Keys[] RainbowEmoteKeys { get; private set; } = (Keys[])DefaultRainbowEmoteKeys.Clone();
        public bool HasExplicitOpenKeys { get; private set; }
        public bool HasExplicitCancelKeys { get; private set; }
        public bool HasWritableDiskConfig => !string.IsNullOrEmpty(_diskConfigPath) && File.Exists(_diskConfigPath);
        public DateTime DiskConfigLastWriteTimeUtc => _lastWriteTimeUtc;
        public string DiskConfigPath => _diskConfigPath;
        public int TotalPages => HasExplicitPages ? Math.Max(1, Pages.Length) : Math.Max(1, (Emotes.Length + PageSize - 1) / PageSize);
        public string ConfigSourceDescription { get; private set; } = "Predeterminados";

        public event Action OnConfigChanged;

        private static DirectiveSpec CreateSpec(int slot, string canonicalName, Keys[] defaultKeys, bool allowEmpty, HashSet<string> aliases)
        {
            string[] arr = new string[aliases.Count];
            aliases.CopyTo(arr);
            return new DirectiveSpec(slot, canonicalName, defaultKeys, allowEmpty, arr);
        }

        private static DirectiveSpec FindDirectiveSpec(string directiveName)
        {
            for (int i = 0; i < DirectiveSpecs.Length; i++)
            {
                if (DirectiveSpecs[i].Aliases.Contains(directiveName))
                {
                    return DirectiveSpecs[i];
                }
            }

            return null;
        }

        /// <summary>
        /// Inicializa la configuración a partir de los metadatos del mod (carpeta o archivo .zip portable).
        /// </summary>
        public void Initialize(EverestModuleMetadata metadata)
        {
            _metadata = metadata;
            ResolveDiskPath();
            Reload();
        }

        /// <summary>
        /// Vuelve a cargar emotes y teclas configuradas desde emotes.txt (o archivo lateral/zip).
        /// </summary>
        public void Reload()
        {
            ResolveDiskPath();

            try
            {
                if (!string.IsNullOrEmpty(_diskConfigPath))
                {
                    if (!File.Exists(_diskConfigPath) && IsUnpackedDirectory())
                    {
                        File.WriteAllText(_diskConfigPath, DefaultTemplate, new UTF8Encoding(false));
                    }

                    if (File.Exists(_diskConfigPath))
                    {
                        string content = File.ReadAllText(_diskConfigPath, Encoding.UTF8);
                        ApplyParsedConfig(ParseConfig(content));
                        _lastWriteTimeUtc = File.GetLastWriteTimeUtc(_diskConfigPath);
                        ConfigSourceDescription = _diskConfigPath;
                        Logger.Log(LogLevel.Info, LogTag, $"Cargados {Emotes.Length} emotes ({FormatSummary()}) desde {_diskConfigPath}.");
                        OnConfigChanged?.Invoke();
                        return;
                    }
                }

                string archivePath = _metadata?.PathArchive;
                if (!string.IsNullOrEmpty(archivePath) && File.Exists(archivePath))
                {
                    using ZipArchive zip = ZipFile.OpenRead(archivePath);
                    ZipArchiveEntry entry = zip.GetEntry("emotes.txt") ?? FindZipEmotesEntry(zip);
                    if (entry != null)
                    {
                        using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
                        ApplyParsedConfig(ParseConfig(reader.ReadToEnd()));
                        _lastWriteTimeUtc = File.GetLastWriteTimeUtc(archivePath);
                        ConfigSourceDescription = $"{archivePath}::emotes.txt";
                        Logger.Log(LogLevel.Info, LogTag, $"Cargados {Emotes.Length} emotes ({FormatSummary()}) desde archivo zip portable.");
                        OnConfigChanged?.Invoke();
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Log(LogLevel.Warn, LogTag, $"No se pudo leer emotes.txt, usando predeterminados: {ex.Message}");
            }

            Emotes = (string[])StarterEmotes.Clone();
            Pages = new[] { (string[])StarterEmotes.Clone() };
            HasExplicitPages = true;
            OpenKeys = (Keys[])DefaultOpenKeys.Clone();
            CancelKeys = (Keys[])DefaultCancelKeys.Clone();
            NavUpKeys = (Keys[])DefaultNavUpKeys.Clone();
            NavDownKeys = (Keys[])DefaultNavDownKeys.Clone();
            NavLeftKeys = (Keys[])DefaultNavLeftKeys.Clone();
            NavRightKeys = (Keys[])DefaultNavRightKeys.Clone();
            PrevPageKeys = (Keys[])DefaultPrevPageKeys.Clone();
            NextPageKeys = (Keys[])DefaultNextPageKeys.Clone();
            SpamEmoteKeys = (Keys[])DefaultSpamEmoteKeys.Clone();
            RainbowEmoteKeys = (Keys[])DefaultRainbowEmoteKeys.Clone();
            HasExplicitOpenKeys = false;
            HasExplicitCancelKeys = false;
            ConfigSourceDescription = "Predeterminados";
            OnConfigChanged?.Invoke();
        }

        /// <summary>
        /// Aplica todas las teclas modificadas desde Mod Options y opcionalmente las guarda en emotes.txt.
        /// </summary>
        public void ApplyKeysFromSettings(NrmKeyBindings bindings, bool persistToDisk)
        {
            NrmKeyBindings source = bindings ?? NrmKeyBindings.CreateDefaults();
            var sanitized = new NrmKeyBindings(
                SanitizeKeys(source.OpenKeys, DefaultOpenKeys),
                SanitizeKeys(source.CancelKeys, DefaultCancelKeys),
                SanitizeKeys(source.NavUpKeys, DefaultNavUpKeys),
                SanitizeKeys(source.NavDownKeys, DefaultNavDownKeys),
                SanitizeKeys(source.NavLeftKeys, DefaultNavLeftKeys),
                SanitizeKeys(source.NavRightKeys, DefaultNavRightKeys),
                SanitizeKeys(source.PrevPageKeys, DefaultPrevPageKeys),
                SanitizeKeys(source.NextPageKeys, DefaultNextPageKeys),
                SanitizeKeys(source.SpamEmoteKeys, DefaultSpamEmoteKeys),
                SanitizeKeys(source.RainbowEmoteKeys, DefaultRainbowEmoteKeys, allowEmpty: true));

            OpenKeys = sanitized.OpenKeys;
            CancelKeys = sanitized.CancelKeys;
            NavUpKeys = sanitized.NavUpKeys;
            NavDownKeys = sanitized.NavDownKeys;
            NavLeftKeys = sanitized.NavLeftKeys;
            NavRightKeys = sanitized.NavRightKeys;
            PrevPageKeys = sanitized.PrevPageKeys;
            NextPageKeys = sanitized.NextPageKeys;
            SpamEmoteKeys = sanitized.SpamEmoteKeys;
            RainbowEmoteKeys = sanitized.RainbowEmoteKeys;
            HasExplicitOpenKeys = true;
            HasExplicitCancelKeys = true;

            if (persistToDisk && !string.IsNullOrEmpty(_diskConfigPath))
            {
                try
                {
                    if (!File.Exists(_diskConfigPath) && IsUnpackedDirectory())
                    {
                        File.WriteAllText(_diskConfigPath, DefaultTemplate, new UTF8Encoding(false));
                    }

                    if (File.Exists(_diskConfigPath))
                    {
                        string existing = File.ReadAllText(_diskConfigPath, Encoding.UTF8);
                        string updated = RewriteKeyDirectives(existing, sanitized);
                        File.WriteAllText(_diskConfigPath, updated, new UTF8Encoding(false));
                        _lastWriteTimeUtc = File.GetLastWriteTimeUtc(_diskConfigPath);
                    }
                }
                catch (Exception ex)
                {
                    Logger.Log(LogLevel.Warn, LogTag, $"No se pudieron guardar las teclas en emotes.txt: {ex.Message}");
                }
            }

            Logger.Log(LogLevel.Info, LogTag, $"Teclas actualizadas ({FormatSummary()}).");
        }

        /// <summary>
        /// Sobrecarga de compatibilidad para aplicar únicamente teclas de abrir y cancelar conservando las demás.
        /// </summary>
        public void ApplyKeysFromSettings(IList<Keys> openKeys, IList<Keys> cancelKeys, bool persistToDisk)
        {
            var merged = new NrmKeyBindings(
                SanitizeKeys(openKeys, DefaultOpenKeys),
                SanitizeKeys(cancelKeys, DefaultCancelKeys),
                NavUpKeys,
                NavDownKeys,
                NavLeftKeys,
                NavRightKeys,
                PrevPageKeys,
                NextPageKeys,
                SpamEmoteKeys,
                RainbowEmoteKeys);
            ApplyKeysFromSettings(merged, persistToDisk);
        }

        /// <summary>
        /// Actualiza la lista activa de emotes (modo plano o copia P2P) y la persiste en emotes.txt.
        /// </summary>
        public bool SetEmotes(IList<string> emotes, bool persistToDisk)
        {
            string[] sanitized = SanitizeEmoteList(emotes);
            if (sanitized.Length == 0 && !HasExplicitPages)
            {
                sanitized = (string[])StarterEmotes.Clone();
            }

            Emotes = sanitized;
            HasExplicitPages = false;
            Pages = Array.Empty<string[]>();

            if (persistToDisk && !string.IsNullOrEmpty(_diskConfigPath))
            {
                try
                {
                    if (!File.Exists(_diskConfigPath) && IsUnpackedDirectory())
                    {
                        File.WriteAllText(_diskConfigPath, DefaultTemplate, new UTF8Encoding(false));
                    }

                    if (File.Exists(_diskConfigPath))
                    {
                        string existing = File.ReadAllText(_diskConfigPath, Encoding.UTF8);
                        string updated = RewriteEmotes(existing, sanitized);
                        File.WriteAllText(_diskConfigPath, updated, new UTF8Encoding(false));
                        _lastWriteTimeUtc = File.GetLastWriteTimeUtc(_diskConfigPath);
                    }
                }
                catch (Exception ex)
                {
                    Logger.Log(LogLevel.Warn, LogTag, $"No se pudieron guardar los emotes en emotes.txt: {ex.Message}");
                }
            }

            Logger.Log(LogLevel.Info, LogTag, $"Emotes actualizados ({Emotes.Length} en {TotalPages} pestañas).");
            return true;
        }

        /// <summary>
        /// Actualiza la estructura explícita de pestañas y emotes (preservando pestañas vacías o parciales) y opcionalmente la guarda en emotes.txt.
        /// </summary>
        public bool SetPages(IReadOnlyList<IReadOnlyList<string>> pages, int pageSize, bool persistToDisk)
        {
            int effectiveSize = SanitizePageSize(pageSize);
            List<List<string>> normalized = NormalizePages(pages, effectiveSize);
            string[][] pageArrays = new string[normalized.Count][];
            for (int i = 0; i < normalized.Count; i++)
            {
                pageArrays[i] = normalized[i].ToArray();
            }

            Pages = pageArrays;
            HasExplicitPages = true;
            Emotes = FlattenPages(normalized);

            if (persistToDisk && !string.IsNullOrEmpty(_diskConfigPath))
            {
                try
                {
                    if (!File.Exists(_diskConfigPath) && IsUnpackedDirectory())
                    {
                        File.WriteAllText(_diskConfigPath, DefaultTemplate, new UTF8Encoding(false));
                    }

                    if (File.Exists(_diskConfigPath))
                    {
                        string existing = File.ReadAllText(_diskConfigPath, Encoding.UTF8);
                        string updated = RewritePages(existing, normalized);
                        File.WriteAllText(_diskConfigPath, updated, new UTF8Encoding(false));
                        _lastWriteTimeUtc = File.GetLastWriteTimeUtc(_diskConfigPath);
                    }
                }
                catch (Exception ex)
                {
                    Logger.Log(LogLevel.Warn, LogTag, $"No se pudieron guardar las pestañas en emotes.txt: {ex.Message}");
                }
            }

            Logger.Log(LogLevel.Info, LogTag, $"Pestañas actualizadas ({Pages.Length} pestañas, {Emotes.Length} emotes).");
            return true;
        }

        public List<List<string>> GetEditablePages(int pageSize)
        {
            int effectiveSize = SanitizePageSize(pageSize);
            if (HasExplicitPages && Pages != null && Pages.Length > 0)
            {
                var copy = new List<List<string>>(Pages.Length);
                for (int p = 0; p < Pages.Length; p++)
                {
                    string[] src = Pages[p] ?? Array.Empty<string>();
                    var tab = new List<string>(Math.Min(effectiveSize, src.Length));
                    for (int i = 0; i < src.Length && tab.Count < effectiveSize; i++)
                    {
                        string clean = RepairUnsafeEmote(src[i]);
                        if (!string.IsNullOrEmpty(clean))
                        {
                            tab.Add(clean);
                        }
                    }
                    copy.Add(tab);
                }
                return copy;
            }

            return BuildPagesFromFlat(Emotes, effectiveSize);
        }

        public static List<List<string>> BuildPagesFromFlat(IReadOnlyList<string> flat, int pageSize)
        {
            int effectiveSize = SanitizePageSize(pageSize);
            var pages = new List<List<string>>();
            if (flat != null && flat.Count > 0)
            {
                List<string> cur = null;
                for (int i = 0; i < flat.Count && pages.Count < MaxPages; i++)
                {
                    string clean = RepairUnsafeEmote(flat[i]);
                    if (string.IsNullOrEmpty(clean))
                    {
                        continue;
                    }

                    if (cur == null || cur.Count >= effectiveSize)
                    {
                        if (pages.Count >= MaxPages)
                        {
                            break;
                        }
                        cur = new List<string>(effectiveSize);
                        pages.Add(cur);
                    }
                    cur.Add(clean);
                }
            }

            if (pages.Count == 0)
            {
                pages.Add(new List<string>());
            }

            return pages;
        }

        public static string[] FlattenPages(IReadOnlyList<IReadOnlyList<string>> pages)
        {
            if (pages == null || pages.Count == 0)
            {
                return Array.Empty<string>();
            }

            var flat = new List<string>();
            for (int p = 0; p < pages.Count; p++)
            {
                IReadOnlyList<string> tab = pages[p];
                if (tab == null)
                {
                    continue;
                }

                for (int i = 0; i < tab.Count && flat.Count < MaxEmotes; i++)
                {
                    string clean = RepairUnsafeEmote(tab[i]);
                    if (!string.IsNullOrEmpty(clean))
                    {
                        flat.Add(clean);
                    }
                }
            }

            return flat.ToArray();
        }

        private static List<List<string>> NormalizePages(IReadOnlyList<IReadOnlyList<string>> pages, int pageSize)
        {
            var result = new List<List<string>>();
            if (pages != null)
            {
                for (int p = 0; p < pages.Count && result.Count < MaxPages; p++)
                {
                    IReadOnlyList<string> src = pages[p];
                    var tab = new List<string>();
                    if (src != null)
                    {
                        for (int i = 0; i < src.Count && tab.Count < pageSize; i++)
                        {
                            string clean = RepairUnsafeEmote(src[i]);
                            if (!string.IsNullOrEmpty(clean))
                            {
                                tab.Add(clean);
                            }
                        }
                    }
                    result.Add(tab);
                }
            }

            if (result.Count == 0)
            {
                result.Add(new List<string>());
            }

            return result;
        }

        public static List<List<string>> AddTab(IReadOnlyList<IReadOnlyList<string>> pages, int pageSize = PageSize)
        {
            List<List<string>> result = NormalizePages(pages, SanitizePageSize(pageSize));
            if (result.Count < MaxPages)
            {
                result.Add(new List<string>());
            }
            return result;
        }

        public static List<List<string>> RemoveTab(IReadOnlyList<IReadOnlyList<string>> pages, int pageIndex, int pageSize = PageSize)
        {
            List<List<string>> result = NormalizePages(pages, SanitizePageSize(pageSize));
            if (result.Count <= 1)
            {
                result[0].Clear();
                return result;
            }

            int clamped = Math.Clamp(pageIndex, 0, result.Count - 1);
            result.RemoveAt(clamped);
            return result;
        }

        public static List<List<string>> ClearTab(IReadOnlyList<IReadOnlyList<string>> pages, int pageIndex, int pageSize = PageSize)
        {
            List<List<string>> result = NormalizePages(pages, SanitizePageSize(pageSize));
            int clamped = Math.Clamp(pageIndex, 0, result.Count - 1);
            result[clamped].Clear();
            return result;
        }

        public static List<List<string>> AddOrSetEmoteInTab(
            IReadOnlyList<IReadOnlyList<string>> pages,
            int pageIndex,
            int slotIndex,
            string emote,
            int pageSize = PageSize)
        {
            int effectiveSize = SanitizePageSize(pageSize);
            List<List<string>> result = NormalizePages(pages, effectiveSize);
            string clean = RepairUnsafeEmote(emote);
            if (string.IsNullOrEmpty(clean))
            {
                return result;
            }

            int clampedPage = Math.Clamp(pageIndex, 0, result.Count - 1);
            List<string> tab = result[clampedPage];
            if (slotIndex >= 0 && slotIndex < tab.Count)
            {
                tab[slotIndex] = clean;
            }
            else if (tab.Count < effectiveSize)
            {
                tab.Add(clean);
            }

            return result;
        }

        public static List<List<string>> RemoveEmoteFromTab(
            IReadOnlyList<IReadOnlyList<string>> pages,
            int pageIndex,
            int slotIndex,
            int pageSize = PageSize)
        {
            List<List<string>> result = NormalizePages(pages, SanitizePageSize(pageSize));
            int clampedPage = Math.Clamp(pageIndex, 0, result.Count - 1);
            List<string> tab = result[clampedPage];
            if (slotIndex >= 0 && slotIndex < tab.Count)
            {
                tab.RemoveAt(slotIndex);
            }
            return result;
        }

        public static List<List<string>> ToggleEmoteInTab(
            IReadOnlyList<IReadOnlyList<string>> pages,
            int pageIndex,
            string emote,
            int pageSize,
            int preferredSlot,
            out bool added)
        {
            int effectiveSize = SanitizePageSize(pageSize);
            List<List<string>> result = NormalizePages(pages, effectiveSize);
            added = false;
            string clean = RepairUnsafeEmote(emote);
            if (string.IsNullOrEmpty(clean))
            {
                return result;
            }

            int clampedPage = Math.Clamp(pageIndex, 0, result.Count - 1);
            List<string> tab = result[clampedPage];
            int existingIdx = tab.FindIndex(x => string.Equals(RepairUnsafeEmote(x), clean, StringComparison.Ordinal));
            if (existingIdx >= 0)
            {
                tab.RemoveAt(existingIdx);
                added = false;
                return result;
            }

            if (tab.Count < effectiveSize)
            {
                if (preferredSlot >= 0 && preferredSlot < tab.Count)
                {
                    tab.Insert(preferredSlot, clean);
                }
                else
                {
                    tab.Add(clean);
                }
                added = true;
            }
            return result;
        }

        public static int FindEmoteTabIndex(IReadOnlyList<IReadOnlyList<string>> pages, string emote)
        {
            if (pages == null)
            {
                return -1;
            }

            string clean = RepairUnsafeEmote(emote);
            if (string.IsNullOrEmpty(clean))
            {
                return -1;
            }

            for (int p = 0; p < pages.Count; p++)
            {
                IReadOnlyList<string> tab = pages[p];
                if (tab == null)
                {
                    continue;
                }

                for (int i = 0; i < tab.Count; i++)
                {
                    if (string.Equals(RepairUnsafeEmote(tab[i]), clean, StringComparison.Ordinal))
                    {
                        return p;
                    }
                }
            }

            return -1;
        }

        public static List<List<string>> MoveOrSwapAcrossTabs(
            IReadOnlyList<IReadOnlyList<string>> pages,
            int fromPage,
            int fromSlot,
            int toPage,
            int toSlot,
            int pageSize,
            out int landedPage,
            out int landedSlot)
        {
            int effectiveSize = SanitizePageSize(pageSize);
            List<List<string>> result = NormalizePages(pages, effectiveSize);
            landedPage = fromPage;
            landedSlot = fromSlot;

            if (fromPage < 0 || fromPage >= result.Count || toPage < 0 || toPage >= result.Count)
            {
                return result;
            }

            List<string> srcTab = result[fromPage];
            List<string> dstTab = result[toPage];
            if (fromSlot < 0 || fromSlot >= srcTab.Count)
            {
                return result;
            }

            if (fromPage == toPage)
            {
                if (toSlot >= 0 && toSlot < srcTab.Count)
                {
                    string tmp = srcTab[fromSlot];
                    srcTab[fromSlot] = srcTab[toSlot];
                    srcTab[toSlot] = tmp;
                    landedPage = toPage;
                    landedSlot = toSlot;
                }
                else
                {
                    string item = srcTab[fromSlot];
                    srcTab.RemoveAt(fromSlot);
                    srcTab.Add(item);
                    landedPage = toPage;
                    landedSlot = srcTab.Count - 1;
                }
                return result;
            }

            if (toSlot >= 0 && toSlot < dstTab.Count)
            {
                string tmp = srcTab[fromSlot];
                srcTab[fromSlot] = dstTab[toSlot];
                dstTab[toSlot] = tmp;
                landedPage = toPage;
                landedSlot = toSlot;
            }
            else if (dstTab.Count < effectiveSize)
            {
                string item = srcTab[fromSlot];
                srcTab.RemoveAt(fromSlot);
                dstTab.Add(item);
                landedPage = toPage;
                landedSlot = dstTab.Count - 1;
            }

            return result;
        }

        public static string RewritePages(string existingContent, IReadOnlyList<IReadOnlyList<string>> pages)
        {
            var tokens = new List<string>();
            if (pages != null)
            {
                for (int p = 0; p < pages.Count; p++)
                {
                    if (p > 0)
                    {
                        tokens.Add("@pestana");
                    }

                    IReadOnlyList<string> tab = pages[p];
                    if (tab == null)
                    {
                        continue;
                    }

                    for (int i = 0; i < tab.Count; i++)
                    {
                        string clean = RepairUnsafeEmote(tab[i]);
                        if (!string.IsNullOrEmpty(clean))
                        {
                            tokens.Add(clean);
                        }
                    }
                }
            }

            string lineEnding = existingContent != null && existingContent.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            string normalized = (existingContent ?? string.Empty).TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n');
            string[] sourceLines = normalized.Split('\n');
            int lineCount = sourceLines.Length;
            if (normalized.EndsWith("\n", StringComparison.Ordinal) && lineCount > 0 && sourceLines[lineCount - 1].Length == 0)
            {
                lineCount--;
            }

            var headerLines = new List<string>();
            var trailingLines = new List<string>();
            bool seenBody = false;
            int lastBodyIndex = -1;

            for (int i = 0; i < lineCount; i++)
            {
                string t = sourceLines[i].Trim();
                bool isBodyToken = IsPageMarkerLine(t) ||
                    (t.Length > 0 && !t.StartsWith("#", StringComparison.Ordinal) && !(t.StartsWith("@", StringComparison.Ordinal) && TrySplitDirective(t, out _, out _)));
                if (isBodyToken)
                {
                    lastBodyIndex = i;
                }
            }

            for (int i = 0; i < lineCount; i++)
            {
                string raw = sourceLines[i];
                string t = raw.Trim();
                bool isBodyToken = IsPageMarkerLine(t) ||
                    (t.Length > 0 && !t.StartsWith("#", StringComparison.Ordinal) && !(t.StartsWith("@", StringComparison.Ordinal) && TrySplitDirective(t, out _, out _)));

                if (isBodyToken)
                {
                    seenBody = true;
                    continue;
                }

                if (!seenBody || i < lastBodyIndex)
                {
                    if (!seenBody || t.StartsWith("@", StringComparison.Ordinal))
                    {
                        headerLines.Add(raw);
                    }
                }
                else
                {
                    trailingLines.Add(raw);
                }
            }

            if (headerLines.Count > 0 && headerLines[headerLines.Count - 1].Trim().Length > 0)
            {
                headerLines.Add(string.Empty);
            }

            var output = new List<string>(headerLines.Count + tokens.Count + trailingLines.Count);
            output.AddRange(headerLines);
            for (int i = 0; i < tokens.Count; i++)
            {
                string tk = tokens[i];
                if (tk != "@pestana" && (tk.StartsWith("#", StringComparison.Ordinal) || tk.StartsWith("@", StringComparison.Ordinal)))
                {
                    tk = "\\" + tk;
                }
                output.Add(tk);
            }
            output.AddRange(trailingLines);
            return string.Join(lineEnding, output) + lineEnding;
        }

        private static bool IsPageMarkerLine(string trimmedLine)
        {
            if (string.IsNullOrEmpty(trimmedLine) || trimmedLine[0] != '@')
            {
                return false;
            }

            return trimmedLine.Equals("@pestana", StringComparison.OrdinalIgnoreCase) ||
                   trimmedLine.Equals("@pestaña", StringComparison.OrdinalIgnoreCase) ||
                   trimmedLine.Equals("@nueva_pestana", StringComparison.OrdinalIgnoreCase) ||
                   trimmedLine.Equals("@nueva_pestaña", StringComparison.OrdinalIgnoreCase) ||
                   trimmedLine.Equals("@tab", StringComparison.OrdinalIgnoreCase) ||
                   trimmedLine.Equals("@page", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Mueve un emote de una posición a otra dentro de la rueda.
        /// </summary>
        public static string[] MoveEmote(IReadOnlyList<string> emotes, int fromIndex, int toIndex)
        {
            if (emotes == null || emotes.Count == 0)
            {
                return Array.Empty<string>();
            }

            var list = new List<string>(emotes);
            if (fromIndex < 0 || fromIndex >= list.Count)
            {
                return list.ToArray();
            }

            int clampedTarget = Math.Clamp(toIndex, 0, list.Count - 1);
            if (fromIndex == clampedTarget)
            {
                return list.ToArray();
            }

            string item = list[fromIndex];
            list.RemoveAt(fromIndex);
            list.Insert(clampedTarget, item);
            return list.ToArray();
        }

        /// <summary>
        /// Cambia un emote a la pestaña anterior o siguiente manteniendo su posición relativa.
        /// </summary>
        public static string[] MoveEmoteByPage(IReadOnlyList<string> emotes, int index, int pageDelta, int pageSize = PageSize)
        {
            if (emotes == null || emotes.Count == 0 || pageDelta == 0)
            {
                return emotes != null ? new List<string>(emotes).ToArray() : Array.Empty<string>();
            }

            int effectivePageSize = pageSize > 0 ? pageSize : PageSize;
            int targetIndex = Math.Clamp(index + (pageDelta * effectivePageSize), 0, emotes.Count - 1);
            return MoveEmote(emotes, index, targetIndex);
        }

        /// <summary>
        /// Intercambia dos emotes de posición sin alterar el orden de los demás.
        /// </summary>
        public static string[] SwapEmotes(IReadOnlyList<string> emotes, int indexA, int indexB)
        {
            if (emotes == null || emotes.Count == 0)
            {
                return Array.Empty<string>();
            }

            var list = new List<string>(emotes);
            if (indexA < 0 || indexA >= list.Count || indexB < 0 || indexB >= list.Count || indexA == indexB)
            {
                return list.ToArray();
            }

            string tmp = list[indexA];
            list[indexA] = list[indexB];
            list[indexB] = tmp;
            return list.ToArray();
        }

        /// <summary>
        /// Coloca el emote seleccionado en la posición destino: intercambia si está ocupada
        /// o lo mueve al final si se suelta en un espacio libre de la última pestaña.
        /// </summary>
        public static string[] PlaceEmoteAtTarget(IReadOnlyList<string> emotes, int fromIndex, int targetIndex, out int landedIndex)
        {
            if (emotes == null || emotes.Count == 0)
            {
                landedIndex = -1;
                return Array.Empty<string>();
            }

            if (fromIndex < 0 || fromIndex >= emotes.Count)
            {
                landedIndex = -1;
                return new List<string>(emotes).ToArray();
            }

            if (targetIndex < 0)
            {
                targetIndex = 0;
            }

            if (targetIndex < emotes.Count)
            {
                landedIndex = targetIndex;
                return SwapEmotes(emotes, fromIndex, targetIndex);
            }

            landedIndex = emotes.Count - 1;
            return MoveEmote(emotes, fromIndex, landedIndex);
        }

        /// <summary>
        /// Agrega al final los emotes entrantes que aún no existan en la rueda actual (sin duplicados).
        /// </summary>
        public static string[] MergeEmotes(IReadOnlyList<string> current, IReadOnlyList<string> incoming, out int addedCount)
        {
            var merged = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            addedCount = 0;

            if (current != null)
            {
                for (int i = 0; i < current.Count; i++)
                {
                    string clean = RepairUnsafeEmote(current[i]);
                    if (!string.IsNullOrEmpty(clean) && merged.Count < MaxEmotes && seen.Add(clean))
                    {
                        merged.Add(clean);
                    }
                }
            }

            if (incoming != null)
            {
                for (int i = 0; i < incoming.Count; i++)
                {
                    if (merged.Count >= MaxEmotes)
                    {
                        break;
                    }

                    string clean = RepairUnsafeEmote(incoming[i]);
                    if (!string.IsNullOrEmpty(clean) && seen.Add(clean))
                    {
                        merged.Add(clean);
                        addedCount++;
                    }
                }
            }

            return merged.ToArray();
        }

        /// <summary>
        /// Corrige rutas de emotes con huecos de fotogramas que corrompen la caché del atlas en Celeste.
        /// </summary>
        public static string RepairUnsafeEmote(string emote)
        {
            string clean = emote?.Trim();
            if (string.IsNullOrEmpty(clean))
            {
                return clean;
            }

            return UnsafeEmoteReplacements.TryGetValue(clean, out string replacement)
                ? replacement
                : clean;
        }

        /// <summary>
        /// Repara una lista completa de emotes evitando duplicados tras normalizar rutas inseguras.
        /// </summary>
        public static string[] RepairUnsafeEmotes(IReadOnlyList<string> emotes, out int repairedCount)
        {
            repairedCount = 0;
            if (emotes == null || emotes.Count == 0)
            {
                return Array.Empty<string>();
            }

            var result = new List<string>(Math.Min(emotes.Count, MaxEmotes));
            var seen = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < emotes.Count && result.Count < MaxEmotes; i++)
            {
                string original = emotes[i]?.Trim();
                if (string.IsNullOrEmpty(original))
                {
                    continue;
                }

                string repaired = RepairUnsafeEmote(original);
                if (!string.Equals(original, repaired, StringComparison.Ordinal))
                {
                    repairedCount++;
                }

                if (seen.Add(repaired))
                {
                    result.Add(repaired);
                }
            }

            return result.ToArray();
        }

        /// <summary>
        /// Fusiona al final los emotes nuevos del catálogo evitando duplicados semánticos
        /// (como retratos con distinto número de fotograma o animaciones de la misma expresión).
        /// </summary>
        public static string[] MergeCatalogEmotes(IReadOnlyList<string> current, IReadOnlyList<string> catalog, out int addedCount)
        {
            var merged = new List<string>();
            var seenKeys = new HashSet<string>(StringComparer.Ordinal);
            addedCount = 0;

            if (current != null)
            {
                for (int i = 0; i < current.Count; i++)
                {
                    string clean = RepairUnsafeEmote(current[i]);
                    if (string.IsNullOrEmpty(clean) || merged.Count >= MaxEmotes)
                    {
                        continue;
                    }

                    string key = NormalizeCatalogEmoteKey(clean);
                    if (seenKeys.Add(key))
                    {
                        merged.Add(clean);
                    }
                }
            }

            if (catalog != null)
            {
                for (int i = 0; i < catalog.Count; i++)
                {
                    if (merged.Count >= MaxEmotes)
                    {
                        break;
                    }

                    string clean = RepairUnsafeEmote(catalog[i]);
                    if (string.IsNullOrEmpty(clean))
                    {
                        continue;
                    }

                    string key = NormalizeCatalogEmoteKey(clean);
                    if (seenKeys.Add(key))
                    {
                        merged.Add(clean);
                        addedCount++;
                    }
                }
            }

            return merged.ToArray();
        }

        private static string NormalizeCatalogEmoteKey(string emote)
        {
            string clean = emote?.Trim() ?? string.Empty;
            if (clean.Length >= 2 &&
                clean[1] == ':' &&
                (clean[0] == 'p' || clean[0] == 'P' ||
                 clean[0] == 'i' || clean[0] == 'I' ||
                 clean[0] == 'g' || clean[0] == 'G'))
            {
                char prefix = char.ToLowerInvariant(clean[0]);
                string body = clean.Substring(2).TrimStart();
                int spaceIdx = body.IndexOfAny(new[] { ' ', '\t' });
                if (spaceIdx > 0)
                {
                    body = body.Substring(0, spaceIdx);
                }

                int end = body.Length;
                while (end > 0 && body[end - 1] >= '0' && body[end - 1] <= '9')
                {
                    end--;
                }

                if (end > 0)
                {
                    body = body.Substring(0, end);
                }

                return prefix + ":" + body;
            }

            return clean;
        }

        /// <summary>
        /// Reescribe la sección de emotes dentro de emotes.txt preservando comentarios y directivas de teclas.
        /// </summary>
        public static string RewriteEmotes(string existingContent, IReadOnlyList<string> emotes)
        {
            string lineEnding = existingContent != null && existingContent.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            string normalized = (existingContent ?? string.Empty).TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n');
            string[] sourceLines = normalized.Split('\n');

            int lineCount = sourceLines.Length;
            if (normalized.EndsWith("\n", StringComparison.Ordinal) && lineCount > 0 && sourceLines[lineCount - 1].Length == 0)
            {
                lineCount--;
            }

            var headerLines = new List<string>();
            var trailingLines = new List<string>();
            bool seenEmote = false;
            int lastEmoteSourceIndex = -1;

            for (int i = 0; i < lineCount; i++)
            {
                string trimmed = sourceLines[i].Trim();
                bool isEmoteLine = trimmed.Length > 0 &&
                    !trimmed.StartsWith("#", StringComparison.Ordinal) &&
                    !(trimmed.StartsWith("@", StringComparison.Ordinal) && TrySplitDirective(trimmed, out _, out _));

                if (isEmoteLine)
                {
                    lastEmoteSourceIndex = i;
                }
            }

            for (int i = 0; i < lineCount; i++)
            {
                string raw = sourceLines[i];
                string trimmed = raw.Trim();
                bool isCommentOrDirective = trimmed.Length == 0 ||
                    trimmed.StartsWith("#", StringComparison.Ordinal) ||
                    (trimmed.StartsWith("@", StringComparison.Ordinal) && TrySplitDirective(trimmed, out _, out _));

                if (!isCommentOrDirective)
                {
                    seenEmote = true;
                    continue;
                }

                if (!seenEmote || i < lastEmoteSourceIndex)
                {
                    if (!seenEmote)
                    {
                        headerLines.Add(raw);
                    }
                    else if (trimmed.StartsWith("@", StringComparison.Ordinal))
                    {
                        headerLines.Add(raw);
                    }
                }
                else
                {
                    trailingLines.Add(raw);
                }
            }

            if (headerLines.Count > 0 && headerLines[headerLines.Count - 1].Trim().Length > 0)
            {
                headerLines.Add(string.Empty);
            }

            var output = new List<string>(headerLines.Count + (emotes?.Count ?? 0) + trailingLines.Count);
            output.AddRange(headerLines);

            if (emotes != null)
            {
                for (int i = 0; i < emotes.Count; i++)
                {
                    string clean = emotes[i]?.Trim();
                    if (string.IsNullOrEmpty(clean))
                    {
                        continue;
                    }

                    if (clean.StartsWith("#", StringComparison.Ordinal) || clean.StartsWith("@", StringComparison.Ordinal))
                    {
                        clean = "\\" + clean;
                    }

                    output.Add(clean);
                }
            }

            output.AddRange(trailingLines);
            return string.Join(lineEnding, output) + lineEnding;
        }

        /// <summary>
        /// Analiza un emote con prefijo de color (`c:RRGGBB:Texto`).
        /// </summary>
        public static bool TryParseColoredTextEmote(string raw, out string plainText, out Color color, out string hex)
        {
            plainText = string.Empty;
            color = Color.White;
            hex = "FFFFFF";

            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            string trimmed = raw.Trim();
            if (trimmed.Length < 10 ||
                !trimmed.StartsWith("c:", StringComparison.OrdinalIgnoreCase) ||
                trimmed[8] != ':')
            {
                return false;
            }

            string hexPart = trimmed.Substring(2, 6).ToUpperInvariant();
            if (!uint.TryParse(hexPart, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb))
            {
                return false;
            }

            string body = trimmed.Substring(9).Trim();
            if (string.IsNullOrEmpty(body))
            {
                return false;
            }

            plainText = body;
            hex = hexPart;
            color = new Color((int)((rgb >> 16) & 0xFFu), (int)((rgb >> 8) & 0xFFu), (int)(rgb & 0xFFu));
            return true;
        }

        public static string StripTextColorPrefix(string emote)
        {
            return TryParseColoredTextEmote(emote, out string plain, out _, out _)
                ? plain
                : (emote?.Trim() ?? string.Empty);
        }

        public static bool IsIconEmoteSyntax(string emote)
        {
            if (string.IsNullOrWhiteSpace(emote))
            {
                return false;
            }

            string trimmed = emote.Trim();
            return trimmed.StartsWith("i:", StringComparison.OrdinalIgnoreCase) ||
                   trimmed.StartsWith("g:", StringComparison.OrdinalIgnoreCase) ||
                   trimmed.StartsWith("p:", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsTextEmote(string emote)
        {
            string plain = StripTextColorPrefix(emote);
            return !string.IsNullOrWhiteSpace(plain) && !IsIconEmoteSyntax(plain);
        }

        public static string SanitizeCustomTextEmote(string rawText)
        {
            if (string.IsNullOrWhiteSpace(rawText))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(Math.Min(rawText.Length, MaxCustomTextEmoteLength));
            for (int i = 0; i < rawText.Length; i++)
            {
                char ch = rawText[i];
                if (ch < 32)
                {
                    continue;
                }
                sb.Append(ch);
            }

            string cleaned = sb.ToString().Trim();
            if (cleaned.Length > MaxCustomTextEmoteLength)
            {
                cleaned = cleaned.Substring(0, MaxCustomTextEmoteLength).Trim();
            }

            return cleaned;
        }

        public static string FormatColoredTextEmote(string rawText, string hexOrNull)
        {
            string cleanText = SanitizeCustomTextEmote(rawText);
            if (string.IsNullOrEmpty(cleanText))
            {
                return string.Empty;
            }

            if (string.IsNullOrWhiteSpace(hexOrNull))
            {
                return cleanText;
            }

            string hex = hexOrNull.Trim().TrimStart('#').ToUpperInvariant();
            if (hex == "FFFFFF" || hex.Length != 6 ||
                !uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _))
            {
                return cleanText;
            }

            return $"c:{hex}:{cleanText}";
        }

        /// <summary>
        /// Formatea un emote para mostrarlo legible y compacto en los menús del juego.
        /// </summary>
        public static string FormatEmoteDisplayName(string emote)
        {
            if (string.IsNullOrWhiteSpace(emote))
            {
                return "(vacío)";
            }

            string trimmed = StripTextColorPrefix(emote);
            string label;

            if (trimmed.StartsWith("p:", StringComparison.OrdinalIgnoreCase))
            {
                string body = trimmed.Substring(2);
                int spaceIdx = body.IndexOf(' ');
                if (spaceIdx > 0)
                {
                    body = body.Substring(0, spaceIdx) + " (anim)";
                }
                label = "[Retrato] " + body;
            }
            else if (trimmed.StartsWith("i:", StringComparison.OrdinalIgnoreCase))
            {
                string body = trimmed.Substring(2).Replace("collectables/", string.Empty);
                label = "[Icono] " + body;
            }
            else if (trimmed.StartsWith("g:", StringComparison.OrdinalIgnoreCase))
            {
                string body = trimmed.Substring(2)
                    .Replace("collectables/", string.Empty)
                    .Replace("objects/", string.Empty);
                label = "[Juego] " + body;
            }
            else
            {
                label = trimmed;
            }

            return label.Length > 32 ? label.Substring(0, 29) + "..." : label;
        }

        private static string[] SanitizeEmoteList(IList<string> emotes)
        {
            if (emotes == null || emotes.Count == 0)
            {
                return Array.Empty<string>();
            }

            var list = new List<string>(Math.Min(emotes.Count, MaxEmotes));
            for (int i = 0; i < emotes.Count && list.Count < MaxEmotes; i++)
            {
                string clean = RepairUnsafeEmote(emotes[i]);
                if (!string.IsNullOrEmpty(clean))
                {
                    list.Add(clean);
                }
            }

            return list.ToArray();
        }

        /// <summary>
        /// Normaliza la cantidad de casillas por pestaña a uno de los valores soportados (8, 12 o 16).
        /// </summary>
        public static int SanitizePageSize(int pageSize)
        {
            if (pageSize >= 14)
            {
                return 16;
            }

            if (pageSize >= 10)
            {
                return 12;
            }

            return PageSize;
        }

        /// <summary>
        /// Devuelve la cantidad total de pestañas para el tamaño de página indicado.
        /// </summary>
        public int GetTotalPages(int pageSize)
        {
            if (HasExplicitPages && Pages != null && Pages.Length > 0)
            {
                return Pages.Length;
            }

            int effectiveSize = SanitizePageSize(pageSize);
            return Math.Max(1, (Emotes.Length + effectiveSize - 1) / effectiveSize);
        }

        /// <summary>
        /// Comprueba si el archivo en disco cambió para recargarlo automáticamente sin reiniciar el juego.
        /// </summary>
        public void CheckForHotReload(DateTime utcNow, bool forceCheck = false)
        {
            if (string.IsNullOrEmpty(_diskConfigPath))
            {
                return;
            }

            if (!forceCheck && utcNow - _lastCheckUtc < HotReloadInterval)
            {
                return;
            }

            _lastCheckUtc = utcNow;

            try
            {
                if (!File.Exists(_diskConfigPath))
                {
                    return;
                }

                DateTime currentWriteTime = File.GetLastWriteTimeUtc(_diskConfigPath);
                if (currentWriteTime != _lastWriteTimeUtc)
                {
                    Reload();
                }
            }
            catch
            {
                // Ignora errores transitorios mientras un editor de texto está guardando el archivo.
            }
        }

        /// <summary>
        /// Devuelve los emotes correspondientes a la página indicada (8 casillas por página).
        /// </summary>
        public string[] GetPageEmotes(int pageIndex)
        {
            return GetPageEmotes(pageIndex, PageSize);
        }

        /// <summary>
        /// Devuelve los emotes correspondientes a la página y tamaño de casillas indicados (8, 12 o 16).
        /// </summary>
        public string[] GetPageEmotes(int pageIndex, int pageSize)
        {
            int effectiveSize = SanitizePageSize(pageSize);
            if (HasExplicitPages && Pages != null && Pages.Length > 0)
            {
                int normExplicit = ((pageIndex % Pages.Length) + Pages.Length) % Pages.Length;
                string[] tab = Pages[normExplicit] ?? Array.Empty<string>();
                int sliceCount = Math.Min(effectiveSize, tab.Length);
                if (sliceCount == 0)
                {
                    return Array.Empty<string>();
                }
                var explicitSlice = new string[sliceCount];
                Array.Copy(tab, 0, explicitSlice, 0, sliceCount);
                return explicitSlice;
            }

            if (Emotes.Length == 0)
            {
                return Array.Empty<string>();
            }

            int totalPages = GetTotalPages(effectiveSize);
            int normalizedPage = ((pageIndex % totalPages) + totalPages) % totalPages;
            int start = normalizedPage * effectiveSize;
            int count = Math.Min(effectiveSize, Emotes.Length - start);

            var slice = new string[count];
            Array.Copy(Emotes, start, slice, 0, count);
            return slice;
        }

        /// <summary>
        /// Parsea únicamente la lista de emotes desde el contenido de emotes.txt.
        /// </summary>
        public static string[] ParseEmotes(string content)
        {
            return ParseConfig(content).Emotes;
        }

        /// <summary>
        /// Parsea emotes, marcadores de pestañas (@pestana) y directivas de teclas desde emotes.txt.
        /// </summary>
        public static NrmParsedConfig ParseConfig(string content)
        {
            Keys[][] slotKeys = CreateDefaultSlotMatrix();
            bool hasExplicitOpen = false;
            bool hasExplicitCancel = false;
            var warnings = new List<string>();

            if (string.IsNullOrWhiteSpace(content))
            {
                return BuildParsedConfig((string[])StarterEmotes.Clone(), new[] { (string[])StarterEmotes.Clone() }, true, slotKeys, false, false, Array.Empty<string>());
            }

            string normalized = content.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = normalized.Split('\n');
            var emotes = new List<string>(lines.Length);
            var explicitPages = new List<List<string>> { new List<string>() };
            bool hasExplicitPages = false;

            foreach (string rawLine in lines)
            {
                string trimmed = rawLine.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }

                if (trimmed.StartsWith("\\#", StringComparison.Ordinal) ||
                    trimmed.StartsWith("\\@", StringComparison.Ordinal))
                {
                    trimmed = trimmed.Substring(1);
                    if (!string.IsNullOrWhiteSpace(trimmed))
                    {
                        emotes.Add(trimmed);
                        explicitPages[explicitPages.Count - 1].Add(trimmed);
                    }
                    continue;
                }

                if (IsPageMarkerLine(trimmed))
                {
                    hasExplicitPages = true;
                    if (explicitPages.Count < MaxPages)
                    {
                        explicitPages.Add(new List<string>());
                    }
                    continue;
                }

                if (trimmed.StartsWith("@", StringComparison.Ordinal) && TrySplitDirective(trimmed, out string directiveName, out string directiveValue))
                {
                    DirectiveSpec spec = FindDirectiveSpec(directiveName);
                    if (spec != null)
                    {
                        if (spec.AllowEmpty && IsEmptyKeyDirectiveValue(directiveValue))
                        {
                            slotKeys[spec.Slot] = Array.Empty<Keys>();
                        }
                        else
                        {
                            Keys[] parsed = ParseKeysList(directiveValue, directiveName, warnings);
                            if (parsed.Length > 0)
                            {
                                slotKeys[spec.Slot] = parsed;
                                if (spec.Slot == SlotOpen) hasExplicitOpen = true;
                                if (spec.Slot == SlotCancel) hasExplicitCancel = true;
                            }
                            else
                            {
                                slotKeys[spec.Slot] = (Keys[])spec.DefaultKeys.Clone();
                                if (spec.Slot == SlotOpen) hasExplicitOpen = false;
                                if (spec.Slot == SlotCancel) hasExplicitCancel = false;
                                string fallbackDisplay = spec.DefaultKeys.Length > 0 ? FormatKeysForConfig(spec.DefaultKeys) : "ninguna";
                                warnings.Add($"La directiva '{directiveName}' no tuvo teclas válidas; se usa '{fallbackDisplay}' por defecto.");
                            }
                        }
                    }
                    else
                    {
                        warnings.Add($"Directiva desconocida ignorada: '{directiveName}'. Usa '\\@' si querías un emote literal.");
                    }

                    continue;
                }

                string cleanEmote = RepairUnsafeEmote(trimmed);
                emotes.Add(cleanEmote);
                explicitPages[explicitPages.Count - 1].Add(cleanEmote);
            }

            if (hasExplicitPages)
            {
                string[][] pageArr = new string[explicitPages.Count][];
                for (int i = 0; i < explicitPages.Count; i++)
                {
                    pageArr[i] = explicitPages[i].ToArray();
                }
                return BuildParsedConfig(emotes.ToArray(), pageArr, true, slotKeys, hasExplicitOpen, hasExplicitCancel, warnings.ToArray());
            }

            string[] finalEmotes = emotes.Count > 0 ? emotes.ToArray() : (string[])StarterEmotes.Clone();
            return BuildParsedConfig(finalEmotes, Array.Empty<string[]>(), false, slotKeys, hasExplicitOpen, hasExplicitCancel, warnings.ToArray());
        }

        /// <summary>
        /// Convierte una lista de teclas a una cadena legible compatible con emotes.txt.
        /// </summary>
        public static string FormatKeysForConfig(IEnumerable<Keys> keys)
        {
            if (keys == null)
            {
                return string.Empty;
            }

            var list = new List<Keys>();
            var seen = new HashSet<Keys>();
            foreach (Keys key in keys)
            {
                if (key != Keys.None && seen.Add(key))
                {
                    list.Add(key);
                }
            }

            bool hasBothShift = seen.Contains(Keys.LeftShift) && seen.Contains(Keys.RightShift);
            bool hasBothCtrl = seen.Contains(Keys.LeftControl) && seen.Contains(Keys.RightControl);
            bool hasBothAlt = seen.Contains(Keys.LeftAlt) && seen.Contains(Keys.RightAlt);

            var tokens = new List<string>(list.Count);
            bool wroteShift = false;
            bool wroteCtrl = false;
            bool wroteAlt = false;

            foreach (Keys key in list)
            {
                if (hasBothShift && (key == Keys.LeftShift || key == Keys.RightShift))
                {
                    if (!wroteShift)
                    {
                        tokens.Add("Shift");
                        wroteShift = true;
                    }
                    continue;
                }

                if (hasBothCtrl && (key == Keys.LeftControl || key == Keys.RightControl))
                {
                    if (!wroteCtrl)
                    {
                        tokens.Add("Ctrl");
                        wroteCtrl = true;
                    }
                    continue;
                }

                if (hasBothAlt && (key == Keys.LeftAlt || key == Keys.RightAlt))
                {
                    if (!wroteAlt)
                    {
                        tokens.Add("Alt");
                        wroteAlt = true;
                    }
                    continue;
                }

                if (key >= Keys.D0 && key <= Keys.D9)
                {
                    tokens.Add(((int)key - (int)Keys.D0).ToString(CultureInfo.InvariantCulture));
                    continue;
                }

                tokens.Add(key.ToString());
            }

            return string.Join(", ", tokens);
        }

        /// <summary>
        /// Actualiza las directivas de teclas dentro de emotes.txt preservando todos los comentarios y emotes.
        /// </summary>
        public static string RewriteKeyDirectives(string existingContent, NrmKeyBindings bindings)
        {
            NrmKeyBindings safeBindings = bindings ?? NrmKeyBindings.CreateDefaults();
            string lineEnding = existingContent != null && existingContent.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            string normalized = (existingContent ?? string.Empty).TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n');
            string[] sourceLines = normalized.Split('\n');

            // Si termina en \n, evita agregar una línea vacía extra al final.
            int lineCount = sourceLines.Length;
            if (normalized.EndsWith("\n", StringComparison.Ordinal) && lineCount > 0 && sourceLines[lineCount - 1].Length == 0)
            {
                lineCount--;
            }

            string rainbowText = safeBindings.RainbowEmoteKeys != null && safeBindings.RainbowEmoteKeys.Length > 0
                ? FormatKeysForConfig(safeBindings.RainbowEmoteKeys)
                : "ninguna";

            string[] canonicalLines =
            {
                $"@tecla_abrir = {FormatKeysForConfig(safeBindings.OpenKeys)}",
                $"@tecla_cancelar = {FormatKeysForConfig(safeBindings.CancelKeys)}",
                $"@tecla_arriba = {FormatKeysForConfig(safeBindings.NavUpKeys)}",
                $"@tecla_abajo = {FormatKeysForConfig(safeBindings.NavDownKeys)}",
                $"@tecla_izquierda = {FormatKeysForConfig(safeBindings.NavLeftKeys)}",
                $"@tecla_derecha = {FormatKeysForConfig(safeBindings.NavRightKeys)}",
                $"@pestana_anterior = {FormatKeysForConfig(safeBindings.PrevPageKeys)}",
                $"@pestana_siguiente = {FormatKeysForConfig(safeBindings.NextPageKeys)}",
                $"@tecla_spam = {FormatKeysForConfig(safeBindings.SpamEmoteKeys)}",
                $"@tecla_rainbow = {rainbowText}"
            };

            var output = new List<string>(lineCount + SlotCount);
            var replaced = new bool[SlotCount];
            int lastReplacedIndex = -1;

            for (int i = 0; i < lineCount; i++)
            {
                string raw = sourceLines[i];
                string trimmed = raw.Trim();

                if (trimmed.StartsWith("@", StringComparison.Ordinal) &&
                    TrySplitDirective(trimmed, out string directiveName, out _))
                {
                    DirectiveSpec spec = FindDirectiveSpec(directiveName);
                    if (spec != null)
                    {
                        if (!replaced[spec.Slot])
                        {
                            lastReplacedIndex = output.Count;
                            output.Add(canonicalLines[spec.Slot]);
                            replaced[spec.Slot] = true;
                        }
                        continue;
                    }
                }

                output.Add(raw);
            }

            int headerEndIndex = 0;
            while (headerEndIndex < output.Count && output[headerEndIndex].Trim().StartsWith("#", StringComparison.Ordinal))
            {
                headerEndIndex++;
            }

            int insertAt = lastReplacedIndex >= 0 ? lastReplacedIndex + 1 : headerEndIndex;
            for (int s = 0; s < SlotCount; s++)
            {
                if (!replaced[s])
                {
                    output.Insert(insertAt, canonicalLines[s]);
                    insertAt++;
                }
            }

            return string.Join(lineEnding, output) + lineEnding;
        }

        /// <summary>
        /// Sobrecarga de compatibilidad para actualizar únicamente abrir y cancelar preservando las demás directivas.
        /// </summary>
        public static string RewriteKeyDirectives(string existingContent, Keys[] openKeys, Keys[] cancelKeys)
        {
            NrmParsedConfig current = ParseConfig(existingContent);
            var merged = new NrmKeyBindings(
                openKeys,
                cancelKeys,
                current.NavUpKeys,
                current.NavDownKeys,
                current.NavLeftKeys,
                current.NavRightKeys,
                current.PrevPageKeys,
                current.NextPageKeys,
                current.SpamEmoteKeys,
                current.RainbowEmoteKeys);
            return RewriteKeyDirectives(existingContent, merged);
        }

        private static Keys[][] CreateDefaultSlotMatrix()
        {
            var matrix = new Keys[SlotCount][];
            for (int i = 0; i < DirectiveSpecs.Length; i++)
            {
                DirectiveSpec spec = DirectiveSpecs[i];
                matrix[spec.Slot] = (Keys[])spec.DefaultKeys.Clone();
            }
            return matrix;
        }

        private static NrmParsedConfig BuildParsedConfig(
            string[] emotes,
            string[][] pages,
            bool hasExplicitPages,
            Keys[][] slotKeys,
            bool hasExplicitOpen,
            bool hasExplicitCancel,
            string[] warnings)
        {
            return new NrmParsedConfig(
                emotes,
                pages,
                hasExplicitPages,
                slotKeys[SlotOpen],
                slotKeys[SlotCancel],
                slotKeys[SlotNavUp],
                slotKeys[SlotNavDown],
                slotKeys[SlotNavLeft],
                slotKeys[SlotNavRight],
                slotKeys[SlotPrevPage],
                slotKeys[SlotNextPage],
                slotKeys[SlotSpamEmote],
                slotKeys[SlotRainbowEmotes],
                hasExplicitOpen,
                hasExplicitCancel,
                warnings);
        }

        private string FormatSummary()
        {
            return $"abrir: {FormatKeysForConfig(OpenKeys)} | cancelar: {FormatKeysForConfig(CancelKeys)} | pestañas: {FormatKeysForConfig(PrevPageKeys)}/{FormatKeysForConfig(NextPageKeys)}";
        }

        private void ApplyParsedConfig(NrmParsedConfig parsed)
        {
            Emotes = parsed.Emotes;
            Pages = parsed.Pages ?? Array.Empty<string[]>();
            HasExplicitPages = parsed.HasExplicitPages;
            OpenKeys = parsed.OpenKeys;
            CancelKeys = parsed.CancelKeys;
            NavUpKeys = parsed.NavUpKeys;
            NavDownKeys = parsed.NavDownKeys;
            NavLeftKeys = parsed.NavLeftKeys;
            NavRightKeys = parsed.NavRightKeys;
            PrevPageKeys = parsed.PrevPageKeys;
            NextPageKeys = parsed.NextPageKeys;
            SpamEmoteKeys = parsed.SpamEmoteKeys;
            RainbowEmoteKeys = parsed.RainbowEmoteKeys;
            HasExplicitOpenKeys = parsed.HasExplicitOpenKeys;
            HasExplicitCancelKeys = parsed.HasExplicitCancelKeys;

            foreach (string warning in parsed.Warnings)
            {
                Logger.Log(LogLevel.Warn, LogTag, warning);
            }
        }

        private static Keys[] SanitizeKeys(IList<Keys> keys, Keys[] fallback, bool allowEmpty = false)
        {
            if (keys == null || keys.Count == 0)
            {
                return allowEmpty ? Array.Empty<Keys>() : (Keys[])fallback.Clone();
            }

            var list = new List<Keys>(keys.Count);
            var seen = new HashSet<Keys>();
            for (int i = 0; i < keys.Count; i++)
            {
                Keys key = keys[i];
                if (key != Keys.None && Enum.IsDefined(typeof(Keys), key) && seen.Add(key))
                {
                    list.Add(key);
                }
            }

            if (list.Count > 0)
            {
                return list.ToArray();
            }

            return allowEmpty ? Array.Empty<Keys>() : (Keys[])fallback.Clone();
        }

        private static bool IsEmptyKeyDirectiveValue(string rawValue)
        {
            if (string.IsNullOrWhiteSpace(rawValue))
            {
                return true;
            }

            switch (rawValue.Trim().ToLowerInvariant())
            {
                case "ninguna":
                case "ninguno":
                case "none":
                case "off":
                case "sin":
                case "-":
                    return true;
                default:
                    return false;
            }
        }

        private static bool TrySplitDirective(string line, out string name, out string value)
        {
            int eqIndex = line.IndexOf('=');
            int colonIndex = line.IndexOf(':');
            int sepIndex;

            if (eqIndex >= 0 && colonIndex >= 0)
            {
                sepIndex = Math.Min(eqIndex, colonIndex);
            }
            else
            {
                sepIndex = Math.Max(eqIndex, colonIndex);
            }

            if (sepIndex <= 1)
            {
                name = null;
                value = null;
                return false;
            }

            name = line.Substring(0, sepIndex).Trim();
            string rawValue = line.Substring(sepIndex + 1);
            int inlineComment = rawValue.IndexOf('#');
            if (inlineComment >= 0)
            {
                rawValue = rawValue.Substring(0, inlineComment);
            }

            value = rawValue.Trim();
            return true;
        }

        private static Keys[] ParseKeysList(string rawValue, string directiveName, List<string> warnings)
        {
            if (string.IsNullOrWhiteSpace(rawValue))
            {
                return Array.Empty<Keys>();
            }

            string[] tokens = rawValue.Split(KeyListSeparators, StringSplitOptions.RemoveEmptyEntries);
            var result = new List<Keys>(tokens.Length);
            var seen = new HashSet<Keys>();
            var parsedForToken = new List<Keys>(2);

            foreach (string token in tokens)
            {
                parsedForToken.Clear();
                if (!TryParseKeyToken(token, parsedForToken))
                {
                    warnings.Add($"Tecla inválida '{token}' en '{directiveName}'.");
                    continue;
                }

                foreach (Keys key in parsedForToken)
                {
                    if (key != Keys.None && seen.Add(key))
                    {
                        result.Add(key);
                    }
                }
            }

            return result.ToArray();
        }

        private static bool TryParseKeyToken(string token, List<Keys> dest)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return false;
            }

            string clean = token.Trim();
            if (clean.Length == 1 && clean[0] >= '0' && clean[0] <= '9')
            {
                dest.Add((Keys)((int)Keys.D0 + (clean[0] - '0')));
                return true;
            }

            // Rechaza números arbitrarios para evitar que Enum.TryParse acepte enteros sin tecla definida.
            if (int.TryParse(clean, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
            {
                return false;
            }

            switch (clean.ToLowerInvariant())
            {
                case "esc":
                    dest.Add(Keys.Escape);
                    return true;
                case "espacio":
                case "spacebar":
                    dest.Add(Keys.Space);
                    return true;
                case "return":
                case "intro":
                    dest.Add(Keys.Enter);
                    return true;
                case "shift":
                    dest.Add(Keys.LeftShift);
                    dest.Add(Keys.RightShift);
                    return true;
                case "lshift":
                case "shiftizq":
                    dest.Add(Keys.LeftShift);
                    return true;
                case "rshift":
                case "shiftder":
                    dest.Add(Keys.RightShift);
                    return true;
                case "ctrl":
                case "control":
                    dest.Add(Keys.LeftControl);
                    dest.Add(Keys.RightControl);
                    return true;
                case "lctrl":
                case "ctrlizq":
                    dest.Add(Keys.LeftControl);
                    return true;
                case "rctrl":
                case "ctrlder":
                    dest.Add(Keys.RightControl);
                    return true;
                case "alt":
                    dest.Add(Keys.LeftAlt);
                    dest.Add(Keys.RightAlt);
                    return true;
                case "lalt":
                case "altizq":
                    dest.Add(Keys.LeftAlt);
                    return true;
                case "ralt":
                case "altder":
                    dest.Add(Keys.RightAlt);
                    return true;
                case "backspace":
                case "retroceso":
                    dest.Add(Keys.Back);
                    return true;
                case "tabulador":
                    dest.Add(Keys.Tab);
                    return true;
                case "arriba":
                case "flechaarriba":
                    dest.Add(Keys.Up);
                    return true;
                case "abajo":
                case "flechaabajo":
                    dest.Add(Keys.Down);
                    return true;
                case "izquierda":
                case "flechaizquierda":
                    dest.Add(Keys.Left);
                    return true;
                case "derecha":
                case "flechaderecha":
                    dest.Add(Keys.Right);
                    return true;
                case "repag":
                case "pgup":
                    dest.Add(Keys.PageUp);
                    return true;
                case "avpag":
                case "pgdn":
                    dest.Add(Keys.PageDown);
                    return true;
                case "supr":
                case "del":
                    dest.Add(Keys.Delete);
                    return true;
                case "inicio":
                    dest.Add(Keys.Home);
                    return true;
                case "fin":
                    dest.Add(Keys.End);
                    return true;
            }

            if (Enum.TryParse<Keys>(clean, ignoreCase: true, out Keys parsed) &&
                Enum.IsDefined(typeof(Keys), parsed) &&
                parsed != Keys.None)
            {
                dest.Add(parsed);
                return true;
            }

            return false;
        }

        private bool IsUnpackedDirectory()
        {
            return !string.IsNullOrEmpty(_metadata?.PathDirectory) && Directory.Exists(_metadata.PathDirectory);
        }

        private static ZipArchiveEntry FindZipEmotesEntry(ZipArchive zip)
        {
            foreach (ZipArchiveEntry candidate in zip.Entries)
            {
                string name = candidate.FullName.Replace('\\', '/');
                if (name.Equals("emotes.txt", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith("/emotes.txt", StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }
            }

            return null;
        }

        private void ResolveDiskPath()
        {
            if (IsUnpackedDirectory())
            {
                _diskConfigPath = Path.Combine(_metadata.PathDirectory, "emotes.txt");
                return;
            }

            if (!string.IsNullOrEmpty(_metadata?.PathArchive))
            {
                string archiveDir = Path.GetDirectoryName(_metadata.PathArchive);
                if (!string.IsNullOrEmpty(archiveDir))
                {
                    string sidecar = Path.Combine(archiveDir, "NRM_emotes.txt");
                    if (File.Exists(sidecar))
                    {
                        _diskConfigPath = sidecar;
                        return;
                    }
                }
            }

            _diskConfigPath = null;
        }
    }
}
