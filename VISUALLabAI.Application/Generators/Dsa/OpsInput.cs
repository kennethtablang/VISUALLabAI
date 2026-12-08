using System.Text.Json;
using VISUALLabAI.Application.Visualization;

namespace VISUALLabAI.Application.Generators.Dsa;

/// <summary>One operation on a data structure, e.g. <c>push 5</c> or <c>insert 9 at 2</c>.</summary>
public sealed record Op(string Name, int? Value = null, int? Index = null)
{
    public override string ToString() =>
        Name + (Value is { } v ? $" {v}" : "") + (Index is { } i ? (Value is null ? $" {i}" : $" at {i}") : "");
}

/// <summary>What an operation needs besides its name.</summary>
public sealed record OpShape(bool NeedsValue = false, bool NeedsIndex = false);

/// <summary>
/// Validation shared by the operation-driven topics (stack, queue, linked list):
/// <c>{ "ops": [ { "op": "push", "value": 5 }, { "op": "pop" } ], ...extra fields }</c>.
/// </summary>
public static class OpsInput
{
    public const int MaxOps = 12;
    public const int MaxIndex = 20;

    public static ValidationResult Validate(JsonElement input, IReadOnlyDictionary<string, OpShape> shapes,
        int maxOps, out List<Op> ops)
    {
        ops = [];
        if (input.ValueKind != JsonValueKind.Object ||
            !input.TryGetProperty("ops", out var list) || list.ValueKind != JsonValueKind.Array)
        {
            return ValidationResult.Fail("Input must be a list of operations.");
        }

        var count = list.GetArrayLength();
        var example = shapes.First();
        if (count == 0)
            return ValidationResult.Fail($"Add at least one operation, e.g. {Example(example.Key, example.Value)}.");
        if (count > maxOps)
            return ValidationResult.Fail($"Use up to {maxOps} operations at a time.");

        var names = string.Join(", ", shapes.Keys);
        foreach (var item in list.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object ||
                !item.TryGetProperty("op", out var nameEl) || nameEl.ValueKind != JsonValueKind.String)
            {
                return ValidationResult.Fail($"Each operation needs a name: {names}.");
            }

            var name = nameEl.GetString()!;
            var key = shapes.Keys.FirstOrDefault(k => k.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (key is null)
                return ValidationResult.Fail($"“{Clip(name)}” isn’t an operation here. Use: {names}.");
            var shape = shapes[key];

            int? value = null, index = null;
            if (shape.NeedsValue)
            {
                if (!item.TryGetProperty("value", out var v) || v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out var vi))
                    return ValidationResult.Fail($"{key} needs a whole number, e.g. {Example(key, shape)}.");
                if (vi is < ArrayInput.MinValue or > ArrayInput.MaxValue)
                    return ValidationResult.Fail($"Values must be from {ArrayInput.MinValue} to {ArrayInput.MaxValue}.");
                value = vi;
            }

            if (shape.NeedsIndex)
            {
                if (!item.TryGetProperty("index", out var x) || x.ValueKind != JsonValueKind.Number || !x.TryGetInt32(out var xi))
                    return ValidationResult.Fail($"{key} needs a position, e.g. {Example(key, shape)}.");
                if (xi is < 0 or > MaxIndex)
                    return ValidationResult.Fail($"Positions must be from 0 to {MaxIndex}.");
                index = xi;
            }

            ops.Add(new Op(key, value, index));
        }

        return ValidationResult.Ok;
    }

    public static List<Op> Read(JsonElement input, IReadOnlyDictionary<string, OpShape> shapes, int maxOps)
    {
        var result = Validate(input, shapes, maxOps, out var ops);
        return result.IsValid ? ops : throw new ArgumentException(result.Errors[0]);
    }

    /// <summary>Reads a whole-number field such as <c>capacity</c>; null when missing or out of range.</summary>
    public static int? Int(JsonElement input, string name, int min, int max) =>
        input.ValueKind == JsonValueKind.Object && input.TryGetProperty(name, out var e) &&
        e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var v) && v >= min && v <= max
            ? v
            : null;

    private static string Example(string name, OpShape shape) =>
        name + (shape.NeedsValue ? " 5" : "") + (shape.NeedsIndex ? (shape.NeedsValue ? " at 1" : " 1") : "");

    private static string Clip(string s) => s.Length <= 20 ? s : s[..20] + "…";
}

/// <summary>
/// Snapshot for the cell renderer (stack: a vertical column, queue: a horizontal ring).
/// </summary>
/// <param name="Layout"><c>stack</c> or <c>queue</c>.</param>
/// <param name="Cells">Array slots; null = empty.</param>
/// <param name="Pointers">Labels such as <c>top</c>, <c>front</c>, <c>rear</c> → slot index.</param>
/// <param name="Marks">Slot index → <c>active</c>, <c>new</c>, <c>removed</c>, <c>error</c>.</param>
/// <param name="Incoming">Value waiting to go in.</param>
/// <param name="Outgoing">Value just taken out.</param>
/// <param name="Output">Values returned so far (pop/dequeue/peek results, errors).</param>
/// <param name="CurrentOp">The operation being run, e.g. <c>push 5</c>.</param>
public sealed record CellsState(
    string Layout,
    int?[] Cells,
    IReadOnlyDictionary<string, int> Pointers,
    IReadOnlyDictionary<string, string> Marks,
    int? Incoming,
    int? Outgoing,
    IReadOnlyList<string> Output,
    string? CurrentOp);
