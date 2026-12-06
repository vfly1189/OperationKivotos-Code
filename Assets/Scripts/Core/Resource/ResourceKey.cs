using System;

// 레지스트리 장부의 키. 같은 주소라도 타입이 다르면 다른 에셋으로 본다 (예: 같은 경로의 Texture2D와 Sprite)
public readonly struct ResourceKey : IEquatable<ResourceKey>
{
    public readonly string Key;
    public readonly Type Type;

    public ResourceKey(string key, Type type)
    {
        Key = key;
        Type = type;
    }

    public bool Equals(ResourceKey other) => Key == other.Key && Type == other.Type;

    public override int GetHashCode() => (Key, Type).GetHashCode();
}
