using System;

namespace Roda.Application.Interfaces
{
    public interface IRodaCommand
    {
        /// <summary>
        /// Metadata to describe the command, including its unique identifier
        /// </summary>
        IRodaCommandInfo Info { get; }

        /// <summary>
        /// Called by the CommandService when the command is invoked
        /// </summary>
        /// <param name="parameters"></param>
        /// <returns></returns>
        bool Execute(params (string name, object value)[] parameters);
    }
}