using FreneticUtilities.FreneticExtensions;
using Newtonsoft.Json.Linq;
using SwarmUI.Core;
using SwarmUI.Text2Image;
using SwarmUI.Utils;
using System.IO;

namespace SwarmuiRandomTags;

/// <summary>SwarmUI extension that expands prompt tags into random Danbooru tags from local CSV datasets.</summary>
public class SwarmuiRandomTagsExtension : Extension
{
    /// <summary>Parameter group for Random Tags controls in the generation sidebar.</summary>
    public static T2IParamGroup Group;

    /// <summary>Number of random attire tags to select.</summary>
    public static T2IRegisteredParam<int> AttireTagCount;

    /// <summary>Safety filter for attire tags.</summary>
    public static T2IRegisteredParam<string> AttireSafety;

    /// <summary>Whether attire tags containing "cosplay" are allowed.</summary>
    public static T2IRegisteredParam<bool> AllowCosplay;

    /// <summary>Number of random action tags to select.</summary>
    public static T2IRegisteredParam<int> ActionTagCount;

    /// <summary>Safety filter for action tags.</summary>
    public static T2IRegisteredParam<string> ActionSafety;

    /// <summary>Number of random expression tags to select.</summary>
    public static T2IRegisteredParam<int> ExpressionTagCount;

    /// <summary>Safety filter for expression tags.</summary>
    public static T2IRegisteredParam<string> ExpressionSafety;

    /// <summary>Loaded tag datasets and co-occurrence requirements.</summary>
    public static TagDataset Dataset = new([], [], [], [], []);

    const string SelectedAttiresMetaKey = "swarmui_randomtags_selected_attires";
    const string UsedExclusionGroupsMetaKey = "swarmui_randomtags_used_exclusion_groups";
    const int DefaultAttireCount = 6;
    const int DefaultActionCount = 1;
    const int DefaultExpressionCount = 1;
    const int MaxCategoryTags = 20;
    const string DefaultSafety = "All";

    static readonly List<string> SafetyOptions =
    [
        "All///All (Safe + Sensitive + Explicit)",
        "Safe///Safe Only",
        "Sensitive///Safe + Sensitive",
        "NSFW///Sensitive + Explicit",
        "Explicit///Explicit Only"
    ];

    static readonly string[] ExplicitKeywords =
    [
        "sex", "pussy", "penis", "cum", "vaginal", "anal", "oral", "fellatio", "paizuri",
        "masturbation", "ejaculation", "testicle", "clitoris", "anus", "nipple", "nude",
        "naked", "topless", "bottomless", "hentai", "rape", "bondage", "shibari", "bdsm",
        "dildo", "vibrator", "bukkake", "gangbang", "creampie", "ahegao", "erection",
        "genital", "areola", "pubic", "crotch", "groin", "breast_grab", "groping",
        "fingering", "handjob", "footjob", "boobjob", "titfuck", "lactation", "urethra",
        "scrotum", "balls", "condom", "semen", "spread_legs", "girl_on_top", "all_fours",
        "straddling", "cunnilingus", "rimjob", "pegging", "fisting", "orgasm"
    ];

    static readonly string[] SensitiveKeywords =
    [
        "bikini", "swimsuit", "lingerie", "underwear", "panties", "bra", "thong", "g-string",
        "leotard", "bodysuit", "corset", "garters", "garter", "fishnet", "micro_bikini",
        "cleavage", "sideboob", "underboob", "upskirt", "pantyshot", "cameltoe", "see-through",
        "transparent", "sheer", "wet_clothes", "partially_unbuttoned", "undressing",
        "skirt_lift", "shirt_lift", "clothes_lift", "open_shirt", "open_clothes",
        "bare_shoulders", "midriff", "navel", "thighhighs", "pantyhose", "blush",
        "sweat", "drooling", "heavy_breathing", "panting", "heart_in_eye", "buruma",
        "babydoll", "negligee", "pasties", "fundoshi", "sarashi", "bondage_outfit"
    ];

    /// <summary>Supported tag categories.</summary>
    public enum TagCategory
    {
        Attire,
        Action,
        Expression
    }

    /// <summary>Safety classification for a tag.</summary>
    public enum SafetyLevel
    {
        Safe,
        Sensitive,
        Explicit
    }

    /// <summary>Single tag entry with precomputed safety level, cosplay flag, and uniform flag.</summary>
    public readonly record struct TagEntry(string Tag, SafetyLevel Safety, bool IsCosplay, bool IsUniform);

    /// <summary>Immutable container for loaded CSV tag lists and required attire rules.</summary>
    public sealed class TagDataset
    {
        /// <summary>Tags loaded from attire.csv.</summary>
        public TagEntry[] AttireTags;

        /// <summary>Tags loaded from action.csv.</summary>
        public TagEntry[] ActionTags;

        /// <summary>Tags loaded from expression.csv.</summary>
        public TagEntry[] ExpressionTags;

        /// <summary>Mapping from tag name to required attire tags loaded from requiring.txt.</summary>
        public Dictionary<string, string[]> RequiredAttires;

        /// <summary>Normalized NSFW tag set loaded from nsfw_list.txt.</summary>
        public HashSet<string> NsfwTags;

        /// <summary>Initializes a new <see cref="TagDataset"/>.</summary>
        public TagDataset(TagEntry[] attireTags, TagEntry[] actionTags, TagEntry[] expressionTags, Dictionary<string, string[]> requiredAttires, HashSet<string> nsfwTags)
        {
            AttireTags = attireTags;
            ActionTags = actionTags;
            ExpressionTags = expressionTags;
            RequiredAttires = requiredAttires;
            NsfwTags = nsfwTags;
        }

        /// <summary>Returns the tag pool for the specified category.</summary>
        public TagEntry[] GetPool(TagCategory category)
        {
            return category switch
            {
                TagCategory.Attire => AttireTags,
                TagCategory.Action => ActionTags,
                TagCategory.Expression => ExpressionTags,
                _ => []
            };
        }
    }

    /// <inheritdoc/>
    public override void OnPreInit()
    {
        ScriptFiles.Add("Assets/random_tags.js");
    }

    /// <inheritdoc/>
    public override void OnInit()
    {
        Dataset = LoadDataset($"{FilePath}Data");
        RegisterParameters();
        RegisterPromptTags();
    }

    void RegisterParameters()
    {
        Group = new("Random Tags", Toggles: true, Open: false);
        AttireTagCount = T2IParamTypes.Register<int>(new("[RT] Attire Tags", "Number of random attire tags to insert.", $"{DefaultAttireCount}", Min: 0, Max: MaxCategoryTags, Step: 1, ViewType: ParamViewType.SLIDER, Group: Group, OrderPriority: 1));
        AttireSafety = T2IParamTypes.Register<string>(new("[RT] Attire Safety", "Safety filter for random attire tags.", DefaultSafety, GetValues: _ => SafetyOptions, Group: Group, OrderPriority: 2));
        AllowCosplay = T2IParamTypes.Register<bool>(new("[RT] Allow Cosplay", "When disabled, omits attire tags containing the word cosplay.", "false", Group: Group, OrderPriority: 3));
        ActionTagCount = T2IParamTypes.Register<int>(new("[RT] Action Tags", "Number of random action tags to insert.", $"{DefaultActionCount}", Min: 0, Max: MaxCategoryTags, Step: 1, ViewType: ParamViewType.SLIDER, Group: Group, OrderPriority: 4));
        ActionSafety = T2IParamTypes.Register<string>(new("[RT] Action Safety", "Safety filter for random action tags.", DefaultSafety, GetValues: _ => SafetyOptions, Group: Group, OrderPriority: 5));
        ExpressionTagCount = T2IParamTypes.Register<int>(new("[RT] Expression Tags", "Number of random expression tags to insert.", $"{DefaultExpressionCount}", Min: 0, Max: MaxCategoryTags, Step: 1, ViewType: ParamViewType.SLIDER, Group: Group, OrderPriority: 6));
        ExpressionSafety = T2IParamTypes.Register<string>(new("[RT] Expression Safety", "Safety filter for random expression tags.", DefaultSafety, GetValues: _ => SafetyOptions, Group: Group, OrderPriority: 7));
    }

    void RegisterPromptTags()
    {
        T2IPromptHandling.PromptTagProcessors["random_clothes"] = (data, context) => ProcessCategoryTag(TagCategory.Attire, data, context);
        T2IPromptHandling.PromptTagProcessors["random_action"] = (data, context) => ProcessCategoryTag(TagCategory.Action, data, context);
        T2IPromptHandling.PromptTagProcessors["random_expression"] = (data, context) => ProcessCategoryTag(TagCategory.Expression, data, context);
        T2IPromptHandling.PromptTagProcessors["random_tags"] = ProcessCombinedTag;

        T2IPromptHandling.PromptTagLengthEstimators["random_clothes"] = (_, _) => EstimateLength(DefaultAttireCount);
        T2IPromptHandling.PromptTagLengthEstimators["random_action"] = (_, _) => EstimateLength(DefaultActionCount);
        T2IPromptHandling.PromptTagLengthEstimators["random_expression"] = (_, _) => EstimateLength(DefaultExpressionCount);
        T2IPromptHandling.PromptTagLengthEstimators["random_tags"] = (_, _) => EstimateLength(DefaultAttireCount + DefaultActionCount + DefaultExpressionCount);
    }

    static string EstimateLength(int count)
    {
        if (count <= 0)
        {
            return "";
        }
        return string.Join(", ", Enumerable.Repeat("danbooru tag", count));
    }

    static bool IsGroupEnabled(T2IParamInput input)
    {
        if (input is null)
        {
            return false;
        }
        return input.TryGet(AttireTagCount, out _)
            || input.TryGet(ActionTagCount, out _)
            || input.TryGet(ExpressionTagCount, out _)
            || input.TryGet(AttireSafety, out _)
            || input.TryGet(AllowCosplay, out _)
            || input.TryGet(ActionSafety, out _)
            || input.TryGet(ExpressionSafety, out _);
    }

    static int ResolveCount(T2IParamInput input, TagCategory category, string data)
    {
        if (!string.IsNullOrWhiteSpace(data) && int.TryParse(data.Trim(), out int overrideCount))
        {
            return Math.Clamp(overrideCount, 0, MaxCategoryTags);
        }
        int count = category switch
        {
            TagCategory.Attire => input.Get(AttireTagCount, DefaultAttireCount),
            TagCategory.Action => input.Get(ActionTagCount, DefaultActionCount),
            TagCategory.Expression => input.Get(ExpressionTagCount, DefaultExpressionCount),
            _ => 0
        };
        return Math.Clamp(count, 0, MaxCategoryTags);
    }

    static string ResolveSafetyFilter(T2IParamInput input, TagCategory category)
    {
        return category switch
        {
            TagCategory.Attire => input.Get(AttireSafety, DefaultSafety),
            TagCategory.Action => input.Get(ActionSafety, DefaultSafety),
            TagCategory.Expression => input.Get(ExpressionSafety, DefaultSafety),
            _ => DefaultSafety
        };
    }

    static bool MatchesSafety(SafetyLevel level, string filter)
    {
        return filter switch
        {
            "Safe" => level == SafetyLevel.Safe,
            "Sensitive" => level == SafetyLevel.Safe || level == SafetyLevel.Sensitive,
            "NSFW" => level == SafetyLevel.Sensitive || level == SafetyLevel.Explicit,
            "Explicit" => level == SafetyLevel.Explicit,
            _ => true
        };
    }

    static TagEntry[] FilterPool(T2IParamInput input, TagCategory category)
    {
        TagEntry[] pool = Dataset.GetPool(category);
        string safetyFilter = ResolveSafetyFilter(input, category);
        bool allowCosplay = category != TagCategory.Attire || input.Get(AllowCosplay, false);

        if (safetyFilter == DefaultSafety && allowCosplay)
        {
            return pool;
        }

        List<TagEntry> filtered = new(pool.Length);
        foreach (TagEntry entry in pool)
        {
            if (!allowCosplay && entry.IsCosplay)
            {
                continue;
            }
            if (!MatchesSafety(entry.Safety, safetyFilter))
            {
                continue;
            }
            filtered.Add(entry);
        }
        return [.. filtered];
    }

    static HashSet<string> GetSelectedAttires(T2IParamInput input)
    {
        return GetOrCreateMetaSet(input, SelectedAttiresMetaKey);
    }

    static HashSet<string> GetUsedExclusionGroups(T2IParamInput input)
    {
        return GetOrCreateMetaSet(input, UsedExclusionGroupsMetaKey);
    }

    static HashSet<string> GetOrCreateMetaSet(T2IParamInput input, string key)
    {
        if (input is null)
        {
            return [];
        }
        if (input.ExtraMeta.TryGetValue(key, out object existing) && existing is HashSet<string> set)
        {
            return set;
        }
        HashSet<string> created = new(StringComparer.Ordinal);
        input.ExtraMeta[key] = created;
        return created;
    }

    static string FormatTag(string rawTag)
    {
        if (string.IsNullOrEmpty(rawTag))
        {
            return rawTag;
        }
        // Keep symbol-only kaomoji like ^_^ or >_< intact while replacing underscores in word tags with spaces.
        return rawTag.Any(char.IsLetter) ? rawTag.Replace('_', ' ') : rawTag;
    }

    static string ProcessCategoryTag(TagCategory category, string data, T2IPromptHandling.PromptTagContext context)
    {
        if (!IsGroupEnabled(context?.Input))
        {
            return null;
        }
        int count = ResolveCount(context.Input, category, data);
        Random rng = context.Input.GetWildcardRandom();
        HashSet<string> selectedAttires = GetSelectedAttires(context.Input);
        HashSet<string> usedGroups = GetUsedExclusionGroups(context.Input);
        TagEntry[] filteredPool = FilterPool(context.Input, category);
        List<string> chosen = SampleTags(filteredPool, count, rng, usedGroups);
        List<string> output = BuildOutputWithRequirements(context.Input, category, chosen, selectedAttires);
        return string.Join(", ", output.Select(FormatTag));
    }

    static string ProcessCombinedTag(string data, T2IPromptHandling.PromptTagContext context)
    {
        if (!IsGroupEnabled(context?.Input))
        {
            return null;
        }
        Random rng = context.Input.GetWildcardRandom();
        HashSet<string> selectedAttires = GetSelectedAttires(context.Input);
        HashSet<string> usedGroups = GetUsedExclusionGroups(context.Input);
        List<string> output = [];

        int attireCount = ResolveCount(context.Input, TagCategory.Attire, null);
        List<string> attires = SampleTags(FilterPool(context.Input, TagCategory.Attire), attireCount, rng, usedGroups);
        output.AddRange(BuildOutputWithRequirements(context.Input, TagCategory.Attire, attires, selectedAttires));

        int actionCount = ResolveCount(context.Input, TagCategory.Action, null);
        List<string> actions = SampleTags(FilterPool(context.Input, TagCategory.Action), actionCount, rng, usedGroups);
        output.AddRange(BuildOutputWithRequirements(context.Input, TagCategory.Action, actions, selectedAttires));

        int expressionCount = ResolveCount(context.Input, TagCategory.Expression, null);
        List<string> expressions = SampleTags(FilterPool(context.Input, TagCategory.Expression), expressionCount, rng, usedGroups);
        output.AddRange(BuildOutputWithRequirements(context.Input, TagCategory.Expression, expressions, selectedAttires));

        return string.Join(", ", output.Select(FormatTag));
    }

    static List<string> BuildOutputWithRequirements(T2IParamInput input, TagCategory category, List<string> chosen, HashSet<string> selectedAttires)
    {
        List<string> output = [];
        List<string> requiredAdditions = [];
        string attireSafety = ResolveSafetyFilter(input, TagCategory.Attire);
        bool allowCosplay = input.Get(AllowCosplay, false);

        foreach (string tag in chosen)
        {
            if (category == TagCategory.Attire)
            {
                if (selectedAttires.Add(tag))
                {
                    output.Add(tag);
                }
            }
            else
            {
                output.Add(tag);
            }

            if (Dataset.RequiredAttires.TryGetValue(tag, out string[] reqs))
            {
                foreach (string req in reqs)
                {
                    if (!allowCosplay && IsCosplayTag(req))
                    {
                        continue;
                    }
                    if (!MatchesSafety(ClassifySafety(req, Dataset.NsfwTags), attireSafety))
                    {
                        continue;
                    }
                    if (selectedAttires.Add(req))
                    {
                        requiredAdditions.Add(req);
                    }
                }
            }
        }

        if (requiredAdditions.Count > 0)
        {
            output.AddRange(requiredAdditions);
        }
        return output;
    }

    static List<string> SampleTags(TagEntry[] pool, int count, Random rng, HashSet<string> usedExclusionGroups)
    {
        if (pool.Length == 0 || count <= 0)
        {
            return [];
        }
        List<string> result = new(Math.Min(count, pool.Length));
        Dictionary<int, int> swaps = new(Math.Min(count * 2, pool.Length));
        for (int i = 0; i < pool.Length && result.Count < count; i++)
        {
            int j = rng.Next(i, pool.Length);
            int valI = swaps.TryGetValue(i, out int mappedI) ? mappedI : i;
            int valJ = swaps.TryGetValue(j, out int mappedJ) ? mappedJ : j;
            swaps[j] = valI;
            TagEntry picked = pool[valJ];
            if (picked.IsUniform && !usedExclusionGroups.Add("uniform"))
            {
                continue;
            }
            result.Add(picked.Tag);
        }
        return result;
    }

    static bool IsCosplayTag(string tag)
    {
        return tag.Contains("cosplay", StringComparison.OrdinalIgnoreCase);
    }

    static bool IsUniformTag(string tag)
    {
        return tag.Contains("uniform", StringComparison.OrdinalIgnoreCase);
    }

    static SafetyLevel ClassifySafety(string tag, HashSet<string> nsfwTags)
    {
        string low = tag.ToLowerFast();
        foreach (string kw in ExplicitKeywords)
        {
            if (low.Contains(kw, StringComparison.Ordinal))
            {
                return SafetyLevel.Explicit;
            }
        }
        if (nsfwTags.Contains(low))
        {
            return SafetyLevel.Sensitive;
        }
        foreach (string kw in SensitiveKeywords)
        {
            if (low.Contains(kw, StringComparison.Ordinal))
            {
                return SafetyLevel.Sensitive;
            }
        }
        return SafetyLevel.Safe;
    }

    static TagDataset LoadDataset(string dataDir)
    {
        HashSet<string> nsfwTags = LoadNsfwTags(Path.Combine(dataDir, "nsfw_list.txt"));
        TagEntry[] attire = LoadCsvTags(Path.Combine(dataDir, "attire.csv"), nsfwTags);
        TagEntry[] action = LoadCsvTags(Path.Combine(dataDir, "action.csv"), nsfwTags);
        TagEntry[] expression = LoadCsvTags(Path.Combine(dataDir, "expression.csv"), nsfwTags);
        Dictionary<string, string[]> required = LoadRequiredAttires(Path.Combine(dataDir, "requiring.txt"));
        Logs.Info($"[Swarmui-RandomTags] Loaded {attire.Length} attire, {action.Length} action, {expression.Length} expression tags, {required.Count} requirement rules, and {nsfwTags.Count} NSFW tags.");
        return new TagDataset(attire, action, expression, required, nsfwTags);
    }

    static HashSet<string> LoadNsfwTags(string filePath)
    {
        HashSet<string> set = new(StringComparer.Ordinal);
        if (!File.Exists(filePath))
        {
            Logs.Warning($"[Swarmui-RandomTags] Missing NSFW tag list file: {filePath}");
            return set;
        }
        foreach (string rawLine in File.ReadLines(filePath))
        {
            string normalized = rawLine.Trim().ToLowerFast().Replace(' ', '_');
            if (!string.IsNullOrEmpty(normalized))
            {
                set.Add(normalized);
            }
        }
        return set;
    }

    static TagEntry[] LoadCsvTags(string filePath, HashSet<string> nsfwTags)
    {
        if (!File.Exists(filePath))
        {
            Logs.Warning($"[Swarmui-RandomTags] Missing tag dataset file: {filePath}");
            return [];
        }
        List<TagEntry> tags = [];
        bool isHeader = true;
        foreach (string rawLine in File.ReadLines(filePath))
        {
            if (isHeader)
            {
                isHeader = false;
                continue;
            }
            if (string.IsNullOrWhiteSpace(rawLine))
            {
                continue;
            }
            int commaIdx = rawLine.IndexOf(',');
            string tag = (commaIdx >= 0 ? rawLine[..commaIdx] : rawLine).Trim();
            if (!string.IsNullOrEmpty(tag))
            {
                tags.Add(new TagEntry(tag, ClassifySafety(tag, nsfwTags), IsCosplayTag(tag), IsUniformTag(tag)));
            }
        }
        return [.. tags];
    }

    static Dictionary<string, string[]> LoadRequiredAttires(string filePath)
    {
        Dictionary<string, string[]> map = new(StringComparer.Ordinal);
        if (!File.Exists(filePath))
        {
            Logs.Warning($"[Swarmui-RandomTags] Missing tag requirement file: {filePath}");
            return map;
        }
        foreach (string rawLine in File.ReadLines(filePath))
        {
            if (string.IsNullOrWhiteSpace(rawLine))
            {
                continue;
            }
            try
            {
                JObject obj = JObject.Parse(rawLine);
                string tag = obj["tag"]?.ToString().Trim();
                JArray reqArray = obj["required_attires"] as JArray;
                if (string.IsNullOrEmpty(tag) || reqArray is null || reqArray.Count == 0)
                {
                    continue;
                }
                string[] reqs = [.. reqArray.Select(t => t.ToString().Trim()).Where(t => !string.IsNullOrEmpty(t))];
                if (reqs.Length > 0)
                {
                    map[tag] = reqs;
                }
            }
            catch (Exception ex)
            {
                Logs.Warning($"[Swarmui-RandomTags] Failed to parse requirement line '{rawLine}': {ex.Message}");
            }
        }
        return map;
    }
}
