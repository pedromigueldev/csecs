using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace MySourceGenerator.Generators;

[Generator]
public class ComponentGroupGenerator : IIncrementalGenerator
{
    private const int MaxGenerics = 8;

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        Debugger.Launch();
        context.RegisterPostInitializationOutput(ctx =>
        {
            for (int i = 1; i <= MaxGenerics; i++)
            {
                var types = string.Join(", ", Enumerable.Range(1, i).Select(e => $"t{e}"));
                var typesIn = string.Join(", ", Enumerable.Range(1, i).Select(e => $"typeof(t{e})"));
                var wheres = string.Join("\n", Enumerable.Range(1, i).Select(i => $"where t{i} : struct, IComponent"));
                var fields = string.Join("\n", Enumerable.Range(1, i).Select(i => $"public List<t{i}> T{i} = [];"));
                var addParams = string.Join(",", Enumerable.Range(1, i).Select(i => $"t{i} t{i}"));
                var storeAdd = string.Join("\n", Enumerable.Range(1, i).Select(i => $"world.AddStore<t{i}>();"));
                var storeAddEntity = string.Join("\n", Enumerable.Range(1, i).Select(i => $"world.GetStore<t{i}>().AddEntity(entity, t{i});"));
                var classAddEntity = string.Join("\n", Enumerable.Range(1, i).Select(i => $"T{i}.Add(t{i});"));
                var storeRemoveEntity = string.Join("\n", Enumerable.Range(1, i).Select(i => $"world.GetStore<t{i}>().RemoveEntity(entity);"));
                var classRemoveEntity = string.Join("\n", Enumerable.Range(1, i).Select(i => $" T{i}.RemoveSwapBack(i);"));

                var code = $@"
                    #nullable enable
                    namespace cs_ecs;
                    public class ComponentGroup<{types}> : IComponentGroup 
                    {wheres}
                    {{
                        public Type[] InternalTypes {{ get; set; }}  = [{typesIn}];
                        private readonly World world;
                        public List<Entity> entities = [];
                        private readonly Dictionary<Type, object> _componentLists = new();
                        {fields}

                        internal ComponentGroup (World world)
                        {{
                            this.world = world;
                            {storeAdd}
                            {string.Join("\n", Enumerable.Range(1, i).Select(e => $"_componentLists[typeof(t{e})] = T{e};"))}
                        }}

                        public ComponentGroup<{types}> AddEntity(Entity entity, {addParams})
                        {{
                            entities.Add(entity);
                            {storeAddEntity}
                            {classAddEntity}
                            return this;
                        }}

                        public void RemoveEntity(Entity entity)
                        {{  
                            for (int i = 0; i < entities.Count; i++)
                            {{
                                if (entities[i] == entity)
                                {{
                                    entities.RemoveSwapBack(i);
                                    {storeRemoveEntity}
                                    {classRemoveEntity}
                                }}
                            }}
                        }}

                        public List<T>? GetComponentList<T>() where T : struct, IComponent
                        {{
                            if (_componentLists.TryGetValue(typeof(T), out var list))
                                return list as List<T>;
                            return null;
                        }}
                    }}
                ";

                ctx.AddSource($"ComponentGroup{i}.g.cs", SourceText.From(code, Encoding.UTF8));
            }

            var codeExt = @"
                namespace cs_ecs;
                public static class CGImpl {";
                
            // var enityExtensionBody = string.Join("\n ", Enumerable.Range(1, MaxGenerics).Select(i =>
            // {
            //     var types = string.Join(", ", Enumerable.Range(1, i).Select(e => $"t{e}"));
            //     var wheres = string.Join("\n", Enumerable.Range(1, i).Select(i => $"where t{i} : struct, IComponent"));
            //     var addParams = string.Join(",", Enumerable.Range(1, i).Select(i => $"t{i} T{i}"));
            //     var passParams = string.Join(",", Enumerable.Range(1, i).Select(i => $"T{i}"));
            //     return $@"
            //         public Entity AddEntityWith<{types}>(ComponentGroup<{types}> with, {addParams})
            //         {wheres}
            //         {{
            //             with.AddEntity(entity, {passParams});
            //             return entity;
            //         }}
            //     ";
            // }));
            
            // codeExt += $@"
            //     extension (Entity entity)
            //     {{
            //         {enityExtensionBody}
            //     }}
            // ";

            var worldExtensionBody = string.Join("\n ", Enumerable.Range(1, MaxGenerics).Select(i =>
            {
                var types = string.Join(", ", Enumerable.Range(1, i).Select(e => $"t{e}"));
                var wheres = string.Join("\n", Enumerable.Range(1, i).Select(i => $"where t{i} : struct, IComponent"));
                var addParams = string.Join(",", Enumerable.Range(1, i).Select(i => $"t{i} T{i}"));
                var passParams = string.Join(",", Enumerable.Range(1, i).Select(i => $"T{i}"));
                return $@"
                    public Entity AddEntityWith<{types}>({addParams})
                    {wheres}
                    {{
                        var entity = world.CreateEntity();
                        world.GetGroup<{types}>().AddEntity(entity, {passParams});
                        return entity;
                    }}

                    public ComponentGroup<{types}> GetGroup<{types}>()
                    {wheres}
                    {{
                        var key = typeof(ComponentGroup<{types}>);
                        if (!world.ComponentGroups.ContainsKey(key))
                            world.ComponentGroups[key] = new ComponentGroup<{types}>(world);
                        return (ComponentGroup<{types}>)world.ComponentGroups[key];
                    }}
                ";
            }));

            codeExt += $@"
                extension (World world)
                {{
                    {worldExtensionBody}
                }}
            ";
            codeExt += "}";
            ctx.AddSource("ComponentGroupExtensions.g.cs", SourceText.From(codeExt, Encoding.UTF8));
            CreateWith(ctx);
        });
    }


    static void CreateWith (IncrementalGeneratorPostInitializationContext ctx)
    {
        for (int i = 1; i <= MaxGenerics; i++)
        {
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

            ctx.AddSource($"With{i}.g.cs", SourceText.From(code, Encoding.UTF8));
        }
    }
}