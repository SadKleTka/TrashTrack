using Enum.Enums;

namespace Models.DefaultModels;

/// <summary>
/// Результат выполнения команды вместе с данными
/// </summary>
public class DataExecuteResult<T> : ExecuteResult
{
    public DataExecuteResult() {}

    public DataExecuteResult(string message, ExecuteState state, string code, T? data = default)
        : base(message, state, code)
    {
        Data = data;
    }

    /// <summary>
    /// Данные результата
    /// </summary>
    public T? Data { get; set; }
}
