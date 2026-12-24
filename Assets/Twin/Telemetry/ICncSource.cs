namespace Workshop
{
    // Источник предоставляет текущие показания, но не управляет движением станка.
    public interface ICncSource
    {
        Machine Data { get; }
    }
}
