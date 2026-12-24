namespace Workshop
{
    /// <summary>Общий интерфейс для источников показаний ЧПУ. Позволяет менять источник без изменения расчётов станка.</summary>
    public interface ICncSource
    {
        /// <summary>Текущий набор показаний или null, если источник ещё не получил корректные данные.</summary>
        Machine Data { get; }
    }
}
