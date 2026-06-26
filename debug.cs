

using System;
class HelloWorld {
  static void Main() {
    var i = 8;
     var types = string.Join(", ", Enumerable.Range(1, i).Select(e => $"t{e}"));
            var wheres = string.Join("\n", Enumerable.Range(1, i).Select(i => $"where t{i} : struct, IComponent"));
            var fields = string.Join("\n", Enumerable.Range(1, i).Select(i => $"public readonly ReadOnlySequence<t{i}>? _list{i} = null;"));

            var hasFieldsFalse = string.Join("\n", Enumerable.Range(1, i).Select(i => $"bool hasT{i} = false;"));
            var typeChecks = string.Join("\n", Enumerable.Range(0, i).Select(i => 
            {
                var typeNum = i + 1;
                return $"if (type == typeof(t{typeNum})) hasT{typeNum} = true;";
            }));
            var ors = string.Join("||", Enumerable.Range(1, i).Select(i => $" !hasT{i} "));
            var assignments = string.Join("\n", Enumerable.Range(1, i).Select(i => $"var list{i} = group.GetComponentList<t{i}>();"));
            var nullChecks = string.Join("&&", Enumerable.Range(1, i).Select(i => $" list{i} != null "));
            var clsNullChecks = string.Join("&&", Enumerable.Range(1, i).Select(i => $" _list{i} != null "));
            var clsAssingments = string.Join("\n", Enumerable.Range(1, i).Select(i => $"_list{i} = list{i};"));
            var counts = string.Join(",", Enumerable.Range(1, i).Select(i => $"_list{i}.Count"));
            var accesss = string.Join(",", Enumerable.Range(1, i).Select(i => $"_list{i}[j]"));
            var code = @$"
                #nullable enable
                using System.Buffers;
                using System.Collections;
                namespace cs_ecs;
                public class With<{types}> : IEnumerable<({types}, int)>
                {wheres}
                {{
                    private readonly List<({string.Join(", ", Enumerable.Range(1, i).Select(i => $"ReadOnlySequence<t{i}>?"))})> _matches = new();
                    public int Count {{ get; private set; }} = 0;
                    {fields}

                    public With(World world)
                    {{
                        foreach (var kvp in world.ComponentGroups)
                        {{
                            var group = kvp.Value;
                            
                            var types = group.InternalTypes;
                            {hasFieldsFalse}
                            
                            foreach (var type in types)
                            {{
                                {typeChecks}
                            }}
                            
                            if ({ors})
                                continue;
                            
                            {assignments}
                            
                            if ({nullChecks})
                            {{
                                // Store this match instead of breaking
                                _matches.Add(({string.Join(", ", Enumerable.Range(1, i).Select(i => $"list{i}"))}));
                            }}
                        }}

                        if (_matches.Count > 0)
                        {{
                            var firstMatch = _matches[0];
                            {string.Join("\n", Enumerable.Range(1, i).Select(i => $"_list{i} = firstMatch.Item{i};"))}
                            Count = Ext.MinCount({counts});
                        }}
                    }}

                    public IEnumerable<({types}, int)> GetEnumerator()
                    {{
                        foreach (var match in _matches)
                        {{
                            // Calculate count for this match
                            var count = Ext.MinCount({string.Join(", ", Enumerable.Range(1, i).Select(i => $"match.Item{i}.Count"))});
                            for (int j = 0; j < count; j++)
                            {{
                                yield return ({string.Join(", ", Enumerable.Range(1, i).Select(i => $"match.Item{i}[j]"))}, j);
                            }}
                        }}
                    }}

                    IEnumerator IEnumerable.GetEnumerator()
                    {{
                        return GetEnumerator();
                    }}
                }}
            ";
    Console.WriteLine(code);
            
  }
}