namespace Application.Common.Localization;

/// <summary>
/// Англійські назви системних записів довідників. Клієнт дістає їх за ідентифікатором
/// (ключ <c>dict.{id}</c>); записи компаній лишаються такими, як їх ввели.
/// </summary>
public static class SystemDictionaryNames
{
    private const string Generic = " (generic)";
    private const string GenericFirst = "generic ";

    /// <summary>Англійська назва системного запису; службові моделі — за назвою типу.</summary>
    public static bool TryEnglish(string title, out string english)
    {
        // Службова модель буває названа й «generic напівпричіп».
        if (title.StartsWith(GenericFirst, StringComparison.Ordinal))
        {
            var known = English.TryGetValue(title[GenericFirst.Length..].ToLowerInvariant(), out var kind);
            english = known ? GenericFirst + kind : title;
            return known;
        }

        var generic = title.EndsWith(Generic, StringComparison.Ordinal);
        if (!English.TryGetValue((generic ? title[..^Generic.Length] : title).ToLowerInvariant(), out var name))
        {
            english = title;
            return false;
        }

        english = generic ? name + Generic : name;
        return true;
    }

    public static readonly IReadOnlyDictionary<string, string> English = new Dictionary<string, string>
    {
        // ролі
        ["owner"] = "owner",
        ["admin"] = "administrator",
        ["worker"] = "worker",
        ["appdeveloper"] = "app developer",
        // статуси інструмента
        ["доступний"] = "available",
        ["використовується"] = "in use",
        ["на обслуговуванні"] = "in maintenance",
        ["втрачений"] = "lost",
        ["списаний"] = "written off",
        // типи локацій
        ["склад"] = "warehouse",
        ["об'єкт"] = "site",
        ["офіс"] = "office",
        ["майстерня"] = "workshop",
        ["автомобіль"] = "vehicle",
        ["інше"] = "other",
        // типи й підтипи інструмента
        ["дриль"] = "drill",
        ["шуруповерт"] = "screwdriver",
        ["перфоратор"] = "rotary hammer",
        ["болгарка"] = "angle grinder",
        ["пила"] = "saw",
        ["лобзик"] = "jigsaw",
        ["молоток"] = "hammer",
        ["викрутка"] = "hand screwdriver",
        ["бетономішалка"] = "concrete mixer",
        ["тример"] = "trimmer",
        ["електричний"] = "electric",
        ["бензиновий"] = "petrol",
        ["ручний"] = "manual",
        // статуси техніки
        ["в роботі"] = "in service",
        ["на то"] = "in scheduled maintenance",
        ["в ремонті"] = "under repair",
        ["простій"] = "idle",
        ["списана"] = "written off",
        // документи техніки
        ["осцпв"] = "third-party insurance",
        ["каско"] = "hull insurance",
        ["техпаспорт"] = "registration certificate",
        ["дозвіл"] = "permit",
        ["тахограф"] = "tachograph",
        // категорії техніки
        ["бус"] = "van",
        ["мікроавтобус"] = "minibus",
        ["вантажівка"] = "truck",
        ["сідловий тягач"] = "tractor unit",
        ["самоскид"] = "dump truck",
        ["фургон"] = "box van",
        ["легковий"] = "car",
        ["пікап"] = "pickup",
        ["причіп"] = "trailer",
        ["напівпричіп"] = "semi-trailer",
        ["автокран"] = "mobile crane",
        ["автовишка"] = "aerial platform",
        ["бетонозмішувач"] = "concrete mixer truck",
        ["екскаватор"] = "excavator",
        ["екскаватор-навантажувач"] = "backhoe loader",
        ["бульдозер"] = "bulldozer",
        ["фронтальний навантажувач"] = "wheel loader",
        ["автогрейдер"] = "grader",
        ["каток"] = "road roller",
        ["трактор"] = "tractor",
        // вбудовані контури камери (інші назви — вище)
        ["загальна рамка"] = "generic frame",
        ["загальний"] = "generic",
        ["легковик"] = "car"
    };
}
