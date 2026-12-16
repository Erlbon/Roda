namespace Roda.Application.Interfaces
{
    /// <summary>
    /// Roda addition (16 Dec 2026, 3242A, the Spoke rule): a command whose menu line is greyed, with the reason beside it,
    /// while the program behind it is not there. Null while it works. A command that also implements INotifyPropertyChanged
    /// raises "GreyedReason" when it changes.
    /// </summary>
    public interface IRodaCommandGreyed
    {
        string GreyedReason { get; }
    }
}
