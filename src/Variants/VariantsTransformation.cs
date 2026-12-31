using Gherkin.Ast;
using Reqnroll.Parser;

namespace Ohirok.Variants
{
    /// <summary>
    /// Turns variants into Examples, so Reqnroll generates one test per variant through its own Scenario Outline
    /// support (row tests on every runner, one pickle per test).
    /// <para>
    /// Variants are tags of a configured key and the rows of Examples tables tagged <c>@variants</c>. For each key, the
    /// tags come from the most specific level that declares the key: the scenario's, else its rule's, else the
    /// feature's. They are removed from those levels and put on the Examples blocks instead, one block per combination,
    /// so every generated test carries only its own variant tags. A Scenario Outline keeps its other Examples; each
    /// block is repeated per combination with the variant columns added, except for a key the block already has a column
    /// for, whose values come from the block.
    /// </para>
    /// </summary>
    public sealed class VariantsTransformation(IEnumerable<string> keys, string? tableTag = "variants",
        string? pairwiseTag = "pairwise", string? excludingTag = "excluding")
    {
        readonly string[] _keys = keys?.Where(k => !string.IsNullOrWhiteSpace(k)).Select(k => k.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray() ?? [];

        public ReqnrollDocument Transform(ReqnrollDocument document)
        {
            if (document.ReqnrollFeature == null) return document;

            var feature = document.ReqnrollFeature;
            var featureVariants = Extract(feature.Tags, out var featureTags);
            var featurePairwise = HasTag(feature.Tags, pairwiseTag);
            // Reqnroll's provider understands culture names (en-US) the way its parser does.
            var language = feature.Language ?? "en";
            var examplesKeyword = new ReqnrollGherkinDialectProvider(language).GetDialect(language, feature.Location).ExamplesKeywords
                .FirstOrDefault(k => k.Trim().Length > 0)?.Trim() ?? "Examples";

            var changed = featureVariants.Count > 0;
            var children = new List<IHasLocation>();
            foreach (var child in feature.Children)
            {
                switch (child)
                {
                    case Scenario scenario:
                        children.Add(Expand(scenario, featureVariants, featurePairwise, examplesKeyword, ref changed));
                        break;
                    case Rule rule:
                        var ruleVariants = Extract(rule.Tags, out var ruleTags);
                        changed |= ruleVariants.Count > 0;
                        var inherited = Merge(featureVariants, ruleVariants);
                        var pairwise = featurePairwise || HasTag(rule.Tags, pairwiseTag);
                        var ruleChildren = rule.Children
                            .Select(c => c is Scenario s ? Expand(s, inherited, pairwise, examplesKeyword, ref changed) : c)
                            .ToArray();
                        children.Add(new Rule(ruleTags, rule.Location, rule.Keyword, rule.Name, rule.Description, ruleChildren));
                        break;
                    default:
                        children.Add(child);
                        break;
                }
            }

            if (!changed) return document;

            var transformedFeature = new ReqnrollFeature(featureTags, feature.Location, feature.Language, feature.Keyword,
                feature.Name, feature.Description, children);
            return new ReqnrollDocument(transformedFeature, document.Comments, document.DocumentLocation);
        }

        IHasLocation Expand(Scenario scenario, IReadOnlyDictionary<string, List<Tag>> inherited, bool pairwise,
            string examplesKeyword, ref bool changed)
        {
            var variants = Merge(inherited, Extract(scenario.Tags, out var scenarioTags));
            var all = scenario.Examples?.ToList() ?? [];
            var tables = all.FindAll(e => HasTag(e.Tags, tableTag));
            var exclusions = all.FindAll(e => !HasTag(e.Tags, tableTag) && HasTag(e.Tags, excludingTag));
            var blocks = all.Except(tables).Except(exclusions).ToList();

            if (variants.Count == 0 && tables.Count == 0)
            {
                if (exclusions.Count > 0)
                    throw new SemanticParserException($"@{excludingTag} has nothing to leave out: the scenario has no variants.", exclusions[0].Location);
                return scenario;
            }

            changed = true;
            var dimensions = Dimensions(variants, tables);
            // A scenario without data is one row without columns.
            if (blocks.Count == 0)
                blocks.Add(new Examples([], scenario.Location, examplesKeyword, "", "", new TableRow(scenario.Location, []), [new TableRow(scenario.Location, [])]));
            var excluded = ReadExclusions(exclusions, dimensions, blocks);
            pairwise |= HasTag(scenario.Tags, pairwiseTag);

            var examples = blocks.SelectMany(block => ExpandExamples(block, dimensions, excluded, pairwise)).ToArray();
            if (examples.Length == 0)
                throw new SemanticParserException($"@{excludingTag} leaves no combination for the scenario \"{scenario.Name}\".", exclusions[0].Location);

            return new ScenarioOutline(scenarioTags, scenario.Location, scenario.Keyword, scenario.Name, scenario.Description,
                scenario.Steps, examples);
        }

        /// <summary>What is combined: each key with its tags, in the order of the keys, then each table of variants.</summary>
        List<Dimension> Dimensions(IReadOnlyDictionary<string, List<Tag>> variants, List<Examples> tables)
        {
            var fromTables = new List<Dimension>();
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var table in tables)
            {
                var columns = Header(table);
                if (columns.FirstOrDefault(c => !taken.Add(c)) is { } column)
                    throw new SemanticParserException($"The column \"{column}\" is in more than one table tagged @{tableTag}.", table.Location);

                var tags = table.Tags.Where(t => !IsTag(t, tableTag)).ToArray();
                fromTables.Add(new Dimension(columns, isTable: true, [.. table.TableBody.Select(row =>
                {
                    var cells = columns.Zip(row.Cells, (name, cell) => new KeyValuePair<string, string>(name, cell.Value)).ToArray();
                    return new VariantChoice(cells, [.. tags, .. cells.SelectMany(c => KeyTag(c.Key, c.Value, row.Location))], row.Location);
                })]));
            }

            return
            [
                .. _keys.Where(k => variants.ContainsKey(k) && !taken.Contains(k)).Select(k => new Dimension([k], isTable: false,
                    [.. variants[k].Select(tag => new VariantChoice([new KeyValuePair<string, string>(k, Value(tag))], [tag], tag.Location))])),
                .. fromTables,
            ];
        }

        /// <summary>The tag a value of a table gets when its column is a configured key, as if it had been a tag. A tag cannot hold a space.</summary>
        IEnumerable<Tag> KeyTag(string column, string value, Location location)
        {
            var key = _keys.FirstOrDefault(k => string.Equals(k, column, StringComparison.OrdinalIgnoreCase));
            return key == null || value.Length == 0 || value.Any(char.IsWhiteSpace) ? [] : [new Tag(location, $"@{key}:{value}")];
        }

        /// <summary>The rows of the exclusion tables, each as its columns with their values.</summary>
        List<Dictionary<string, string>> ReadExclusions(List<Examples> tables, List<Dimension> dimensions, List<Examples> blocks)
        {
            var known = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var cell in dimensions.SelectMany(d => d.Choices).SelectMany(c => c.Cells))
                Know(cell.Key, cell.Value);
            foreach (var block in blocks)
                foreach (var row in block.TableBody)
                    foreach (var cell in Header(block).Zip(row.Cells, (column, c) => (column, c.Value)))
                        Know(cell.column, cell.Value);

            var result = new List<Dictionary<string, string>>();
            foreach (var table in tables)
            {
                var columns = Header(table);
                foreach (var row in table.TableBody)
                {
                    var exclusion = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var (column, cell) in columns.Zip(row.Cells, (column, cell) => (column, cell)))
                    {
                        // A misspelt exclusion would leave out nothing and say nothing.
                        if (!known.TryGetValue(column, out var values))
                            throw new SemanticParserException($"@{excludingTag} names the column \"{column}\", which the scenario does not have.", table.TableHeader.Location);
                        if (!values.Contains(cell.Value))
                            throw new SemanticParserException($"@{excludingTag} names the value \"{cell.Value}\", which the column \"{column}\" does not have.", cell.Location);
                        exclusion[column] = cell.Value;
                    }
                    result.Add(exclusion);
                }
            }
            return result;

            void Know(string column, string value)
            {
                if (!known.TryGetValue(column, out var values)) known[column] = values = new HashSet<string>(StringComparer.Ordinal);
                values.Add(value);
            }
        }

        IEnumerable<Examples> ExpandExamples(Examples block, List<Dimension> all, List<Dictionary<string, string>> exclusions, bool pairwise)
        {
            // Reqnroll's parser rejects an Examples block without a table or without rows, so every block here has both.
            var header = Header(block);
            if (all.Where(d => d.IsTable).SelectMany(d => d.Columns).FirstOrDefault(c => header.Contains(c, StringComparer.OrdinalIgnoreCase)) is { } column)
                throw new SemanticParserException($"The column \"{column}\" is both in the examples and in the table tagged @{tableTag}.", block.Location);
            // A key the block already has a column for takes its values from the block.
            var dimensions = all.Where(d => d.IsTable || !header.Contains(d.Columns[0], StringComparer.OrdinalIgnoreCase)).ToArray();

            var byExclusions = new Dictionary<string, IReadOnlyList<int[]>>(StringComparer.Ordinal);
            var rowsByCombination = new Dictionary<string, (int[] Combination, List<TableRow> Rows)>(StringComparer.Ordinal);
            foreach (var row in block.TableBody)
            {
                var cells = header.Zip(row.Cells, (name, cell) => (name, cell.Value)).ToArray();
                var applying = exclusions.Where(e => Applies(e, cells, dimensions)).ToArray();
                var cacheKey = string.Join(",", applying.Select(e => exclusions.IndexOf(e)));
                if (!byExclusions.TryGetValue(cacheKey, out var combinations))
                {
                    var sizes = dimensions.Select(d => d.Choices.Length).ToArray();
                    var masks = applying.Select(e => dimensions.Select(d => d.Matches(e)).ToArray()).ToArray();
                    byExclusions[cacheKey] = combinations = pairwise
                        ? VariantCombinations.Pairwise(sizes, masks)
                        : VariantCombinations.All(sizes, masks);
                }

                foreach (var combination in combinations)
                {
                    // Padded, so that the text sorts as the numbers do.
                    var key = string.Join(",", combination.Select(i => i.ToString("D6", System.Globalization.CultureInfo.InvariantCulture)));
                    if (!rowsByCombination.TryGetValue(key, out var entry)) rowsByCombination[key] = entry = (combination, []);
                    entry.Rows.Add(row);
                }
            }

            foreach (var (combination, rows) in rowsByCombination.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => e.Value))
            {
                var choices = combination.Select((value, dimension) => dimensions[dimension].Choices[value]).ToArray();
                if (choices.Length == 0)
                {
                    yield return new Examples([.. block.Tags ?? []], block.Location, block.Keyword, block.Name, block.Description, block.TableHeader, [.. rows]);
                    continue;
                }

                var location = choices[0].Location;
                var added = choices.SelectMany(c => c.Cells.Select(cell => (Cell: cell, c.Location))).ToArray();
                var isData = header.Length > 0;
                var description = string.Join(", ", choices.Select(c => c.Description));
                yield return new Examples(
                    [.. block.Tags ?? [], .. choices.SelectMany(c => c.Tags)],
                    isData ? block.Location : location,
                    block.Keyword,
                    string.IsNullOrWhiteSpace(block.Name) ? description : $"{block.Name} ({description})",
                    block.Description,
                    new TableRow(isData ? block.TableHeader.Location : location,
                        [.. block.TableHeader.Cells, .. added.Select(a => new TableCell(a.Location, a.Cell.Key))]),
                    [.. rows.Select(row => new TableRow(isData ? row.Location : location,
                        [.. row.Cells, .. added.Select(a => new TableCell(a.Location, a.Cell.Value))]))]);
            }
        }

        /// <summary>Whether the exclusion can match this row: its columns of the examples do, and the others are variants.</summary>
        static bool Applies(Dictionary<string, string> exclusion, (string Column, string Value)[] row, Dimension[] dimensions)
            => exclusion.All(e => row.Any(c => string.Equals(c.Column, e.Key, StringComparison.OrdinalIgnoreCase))
                ? row.Any(c => string.Equals(c.Column, e.Key, StringComparison.OrdinalIgnoreCase) && string.Equals(c.Value, e.Value, StringComparison.Ordinal))
                : dimensions.Any(d => d.Columns.Contains(e.Key, StringComparer.OrdinalIgnoreCase)));

        static string[] Header(Examples block) => [.. block.TableHeader.Cells.Select(c => c.Value)];

        static bool HasTag(IEnumerable<Tag>? tags, string? name) => tags?.Any(t => IsTag(t, name)) == true;

        static bool IsTag(Tag tag, string? name)
            => !string.IsNullOrWhiteSpace(name) && string.Equals(tag.Name.TrimStart('@'), name!.Trim().TrimStart('@'), StringComparison.OrdinalIgnoreCase);

        /// <summary>The variant tags of one level, by configured key in the key's own spelling, and the other tags.</summary>
        Dictionary<string, List<Tag>> Extract(IEnumerable<Tag> tags, out Tag[] remaining)
        {
            var variants = new Dictionary<string, List<Tag>>(StringComparer.OrdinalIgnoreCase);
            var rest = new List<Tag>();
            foreach (var tag in tags ?? [])
            {
                var key = KeyOf(tag);
                if (key == null)
                {
                    rest.Add(tag);
                    continue;
                }
                if (Value(tag).Length == 0)
                    throw new SemanticParserException($"The variant tag {tag.Name} has no value: write {tag.Name}<value>.", tag.Location);
                if (!variants.TryGetValue(key, out var list)) variants[key] = list = [];
                if (!list.Any(t => string.Equals(Value(t), Value(tag), StringComparison.Ordinal))) list.Add(tag);
            }
            remaining = [.. rest];
            return variants;
        }

        string? KeyOf(Tag tag)
        {
            var name = tag.Name.TrimStart('@');
            var colon = name.IndexOf(':');
            if (colon <= 0) return null;
            var key = name.Substring(0, colon);
            return _keys.FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
        }

        static string Value(Tag tag)
        {
            var name = tag.Name;
            return name.Substring(name.IndexOf(':') + 1).Trim();
        }

        /// <summary>The more specific level replaces a key entirely; keys it does not declare are inherited.</summary>
        static Dictionary<string, List<Tag>> Merge(IReadOnlyDictionary<string, List<Tag>> outer, IReadOnlyDictionary<string, List<Tag>> inner)
        {
            var merged = new Dictionary<string, List<Tag>>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in outer) merged[kv.Key] = kv.Value;
            foreach (var kv in inner) merged[kv.Key] = kv.Value;
            return merged;
        }

        sealed class Dimension(string[] columns, bool isTable, VariantChoice[] choices)
        {
            public string[] Columns { get; } = columns;
            public bool IsTable { get; } = isTable;
            public VariantChoice[] Choices { get; } = choices;

            /// <summary>Which values the exclusion matches; null when it names no column of this dimension.</summary>
            public bool[]? Matches(Dictionary<string, string> exclusion)
                => Columns.Any(exclusion.ContainsKey)
                    ? [.. Choices.Select(choice => choice.Cells.All(cell => !exclusion.TryGetValue(cell.Key, out var value) || string.Equals(cell.Value, value, StringComparison.Ordinal)))]
                    : null;
        }
    }
}
