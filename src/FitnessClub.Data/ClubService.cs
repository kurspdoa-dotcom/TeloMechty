using Microsoft.Data.SqlClient;

namespace FitnessClub;

public sealed partial class ClubService(ClubDatabase database)
{
    private Session? session;

    public void SignOut() => session = null;

    private void RequireAdmin()
    {
        if (session?.Role != "admin")
            throw new InputError("", "Операция доступна только администратору.");
    }

    private static InputError MissingCard() => new("", "Карточка больше недоступна.");

    public static string Message(Exception error) => error switch
    {
        SqlException { Number: 2601 or 2627 } => "Эта почта уже используется для входа.",
        SqlException { Number: 547 } => "У карточки есть связанные записи.",
        SqlException { Number: -2 } => "Время ожидания истекло. Обновите данные.",
        SqlException => "Ошибка работы с БД. Проверьте подключение и права доступа.",
        _ => error.Message
    };
}
