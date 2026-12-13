using System.Collections;
using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Api.Modules;

/// <summary>
/// Порції для списків панелі: <c>?_from=50&amp;_take=50&amp;_sort=fullName&amp;_order=ASC&amp;q=…</c> і
/// фільтри за полями. Пошук, фільтри й сортування застосовуються до всього списку, а
/// віддається лише порція; скільки записів підходить — у <c>Content-Range</c>. Без
/// <c>_take</c> відповідь не змінюється.
/// </summary>
/// <remarks>
/// Працює з готовими DTO, тому бачить те саме, що й клієнт: пошту й телефон, які в базі
/// лежать зашифрованими й у SQL не шукаються. Запит до бази читає весь список, як і раніше.
/// </remarks>
public class ListChunkFilter : IAsyncResultFilter
{
    /// <summary>Позначка в <c>HttpContext.Items</c>: порцію вже вирізала база.</summary>
    public const string AlreadyChunked = "list-chunked";

    private const int MaxTake = 5000;
    private static readonly ConcurrentDictionary<Type, Dictionary<string, PropertyInfo>> Properties = new();
    private static readonly StringComparer Text =
        StringComparer.Create(CultureInfo.GetCultureInfo("uk-UA"), ignoreCase: true);
    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
        { "_from", "_take", "_sort", "_order", "q" };

    public Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        if (HttpMethods.IsGet(request.Method)
            && !context.HttpContext.Items.ContainsKey(AlreadyChunked)
            && int.TryParse(request.Query["_take"], out var take) && take > 0
            && context.Result is ObjectResult { Value: IEnumerable list and not string } result
            && (result.StatusCode ?? StatusCodes.Status200OK) == StatusCodes.Status200OK)
        {
            var (rows, from, total) = Apply(list.Cast<object>().ToList(), request.Query, take);
            result.Value = rows;
            result.DeclaredType = typeof(List<object>);
            Pagination.SetContentRange(context.HttpContext.Response, from, rows.Count, total);
        }

        return next();
    }

    public static (List<object> Rows, int From, int Total) Apply(
        List<object> items, IQueryCollection query, int take)
    {
        _ = int.TryParse(query["_from"], out var from);
        from = Math.Max(from, 0);
        take = Math.Min(take, MaxTake);
        if (items.Count == 0)
            return (items, from, 0);

        var properties = PropertiesOf(items[0].GetType());
        IEnumerable<object> rows = items;

        var search = query["q"].ToString().Trim();
        if (search.Length > 0)
        {
            var texts = properties.Values.Where(p => p.PropertyType == typeof(string)).ToList();
            rows = rows.Where(item => texts.Any(p =>
                (p.GetValue(item) as string)?.Contains(search, StringComparison.OrdinalIgnoreCase) == true));
        }

        foreach (var (key, values) in query)
        {
            var wanted = values.ToString();
            if (Reserved.Contains(key) || wanted.Length == 0)
                continue;
            // Віртуальний фільтр стану видачі: такого поля запис не має.
            if (key == "state" && !properties.ContainsKey(key) && properties.ContainsKey("returnedAt"))
                rows = rows.Where(item => InState(item, properties, wanted));
            // «hasTool=true» — записи з непорожнім ToolId.
            else if (key.StartsWith("has", StringComparison.OrdinalIgnoreCase)
                     && properties.TryGetValue(key[3..] + "Id", out var link))
                rows = rows.Where(item => (link.GetValue(item) is not null).ToString()
                    .Equals(wanted, StringComparison.OrdinalIgnoreCase));
            // Невідомий ключ — параметр самого ендпоінта (період, plate тощо).
            else if (properties.TryGetValue(key, out var property))
                rows = rows.Where(item => Matches(property.GetValue(item), wanted));
        }

        if (properties.TryGetValue(query["_sort"].ToString(), out var order))
        {
            var descending = query["_order"].ToString().Equals("DESC", StringComparison.OrdinalIgnoreCase);
            // Порожні значення — у кінці за будь-якого напрямку, як і в панелі.
            var byEmpty = rows.OrderBy(item => order.GetValue(item) is null);
            var comparer = Comparer<object?>.Create(Compare);
            rows = descending
                ? byEmpty.ThenByDescending(order.GetValue, comparer)
                : byEmpty.ThenBy(order.GetValue, comparer);
        }

        var matching = rows.ToList();
        return (matching.Skip(from).Take(take).ToList(), from, matching.Count);
    }

    private static Dictionary<string, PropertyInfo> PropertiesOf(Type type) =>
        Properties.GetOrAdd(type, t => t.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(p => p.GetIndexParameters().Length == 0)
            .ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase));

    private static bool Matches(object? value, string wanted) => value switch
    {
        null => false,
        string text when wanted.Length > 2 => text.Contains(wanted, StringComparison.OrdinalIgnoreCase),
        _ => string.Equals(Convert.ToString(value, CultureInfo.InvariantCulture), wanted,
            StringComparison.OrdinalIgnoreCase)
    };

    private static bool InState(object item, Dictionary<string, PropertyInfo> properties, string state)
    {
        object? Value(string name) => properties.TryGetValue(name, out var p) ? p.GetValue(item) : null;
        var open = Value("returnedAt") is null;
        return state switch
        {
            "returned" => !open && Value("cancelledAt") is null,
            "overdue" => open && Value("isOverdue") is true,
            "issued" => open,
            _ => true
        };
    }

    private static int Compare(object? left, object? right) => (left, right) switch
    {
        (null, _) or (_, null) => 0,
        (string a, string b) => Text.Compare(a, b),
        (IComparable a, _) when left.GetType() == right.GetType() => a.CompareTo(right),
        _ => Text.Compare(left.ToString(), right.ToString())
    };
}
