using Roda.Application.Interfaces;

namespace Roda.Application.Structs
{
    public struct CommandInvokedEventArgs
    {
        public IRodaCommandInfo CommandInfo;
        public (string name, object value)[] Parameters;
        public bool Result;
    }
}
