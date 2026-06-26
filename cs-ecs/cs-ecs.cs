using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;
namespace cs_ecs;
public interface IComponentGroup
{
    public Type[] InternalTypes { get; set; }
    public List<T>? GetComponentList<T>() where T : struct, IComponent;
};
public readonly record struct Entity(int Id, int Version);
public record World (Vector2 DefaultSize, int MaxValue = 10000)
{
    internal readonly List<Entity> Entities = new (MaxValue);
    internal List<IStore> Stores = new (15);
    internal readonly Dictionary<Type, IComponentGroup> ComponentGroups = new(15);

}
public static class WorldImpl
{
    extension (World self)
    {
        internal Entity CreateEntity()
        {
            if (self.Entities.Count + 1 >= self.MaxValue)
                throw new InvalidOperationException("Max entities reached.");

            var e = new Entity(self.Entities.Count, 1);
            self.Entities.Add(e);
            return e;
        }

        public World AddStore<T> () where T : struct, IComponent
        {
            if (self.Stores.Count >= self.MaxValue)
                throw new InvalidOperationException("Max stores reached.");

            var val = new Store<T>(self);
            self.Stores.Add(val);
            return self;
        }

        public Store<T> GetStore<T>() where T : struct, IComponent
        {
            for (int i = 0; i < self.Stores.Count; i++)
            {
                var store = self.Stores[i];

                if (store.GetType() == typeof(Store<T>))
                    return (Store<T>)self.Stores[i];
            }

            throw new InvalidOperationException(
                $"No store for {typeof(T)} was added into the world.");
        }
    }
}

public class Segment<T> : ReadOnlySequenceSegment<T>
{
    public Segment(ReadOnlyMemory<T> memory) => Memory = memory;
    
    public Segment<T> Append(ReadOnlyMemory<T> nextMemory)
    {
        var next = new Segment<T>(nextMemory) { RunningIndex = RunningIndex + Memory.Length };
        Next = next;
        return next;
    }
}


public static class Ext {
    
    public static int MinCount(params int[] counts)
    {
        int min = int.MaxValue;
        foreach (var count in counts)
        {
            if (count < min)
                min = count;
        }
        return min;
    }
    public static List<Entity> GetEntitiesWith<T> (this List<Entity> entities, Store<T> store) where T : struct, IComponent
    {
        entities.Clear();
        entities.EnsureCapacity(store.Entities.Count);
        entities.AddRange(store.Entities);
        return entities;
    }

    public static List<Entity> WithNo<T>(this List<Entity> buffer, Store<T> store) where T : struct, IComponent
    {
        buffer.Clear();
        buffer.EnsureCapacity(store.Entities.Count);
        buffer.AddRange(store.Entities);
        
        for (int j = buffer.Count - 1; j >= 0; j--)
        {
            if (store.HasEntity(buffer[j]))
                buffer.RemoveSwapBack(j);
        }

        return buffer;
    }

    public static List<Entity> With<T>(this List<Entity> buffer, Store<T> store) where T : struct, IComponent
    {
        buffer.Clear();
        buffer.EnsureCapacity(store.Entities.Count);
        buffer.AddRange(store.Entities);
        
        for (int j = buffer.Count - 1; j >= 0; j--)
        {
            if (!store.HasEntity(buffer[j]))
                buffer.RemoveSwapBack(j);
        }

        return buffer;
    }

    public static List<Entity> And<T>(this List<Entity> span, Store<T> store) where T : struct, IComponent
    {
        for (int j = span.Count - 1; j >= 0; j--)
        {
            if (!store.HasEntity(span[j]))
                span.RemoveSwapBack(j);
        }

        return span;
    }

    public static List<Entity> AndNo<T>(this List<Entity> span, Store<T> store) where T : struct, IComponent
    {
        for (int j = span.Count - 1; j >= 0; j--)
        {
            if (store.HasEntity(span[j]))
                span.RemoveSwapBack(j);
        }

        return span;
    }

    public static void RemoveSwapBack<T>(this List<T> list, int index)
    {
        int last = list.Count - 1;

        if (index != last)
            list[index] = list[last];

        list.RemoveAt(last);
    }
}