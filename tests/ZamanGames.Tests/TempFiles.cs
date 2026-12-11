using Microsoft.Data.Sqlite;

namespace ZamanGames.Tests;

/// <summary>
/// Deletes a test's temporary database files. On Windows a SQLite file stays locked until every
/// pooled connection to it is closed, so the pool is cleared first and the delete is retried
/// briefly instead of failing the test in Dispose.
/// </summary>
internal static class TempFiles
{
    public static void DeleteDirectory(string path)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        SqliteConnection.ClearAllPools();

        for (var attempt = 0; attempt < 20; attempt++)
        {
            try
            {
                Directory.Delete(path, recursive: true);
                return;
            }
            catch (IOException) when (attempt < 19)
            {
                Thread.Sleep(100);
                SqliteConnection.ClearAllPools();
            }
            catch (UnauthorizedAccessException) when (attempt < 19)
            {
                Thread.Sleep(100);
                SqliteConnection.ClearAllPools();
            }
        }
    }

    public static void DeleteFile(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        SqliteConnection.ClearAllPools();

        for (var attempt = 0; attempt < 20; attempt++)
        {
            try
            {
                File.Delete(path);
                return;
            }
            catch (IOException) when (attempt < 19)
            {
                Thread.Sleep(100);
                SqliteConnection.ClearAllPools();
            }
        }
    }
}
