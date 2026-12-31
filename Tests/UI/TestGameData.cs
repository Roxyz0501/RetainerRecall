using Dalamud.Game;
using Dalamud.Plugin.Services;
using Lumina;
using Lumina.Data;
using Lumina.Excel;

internal sealed class TestGameData(GameData game) : IDataManager
{
    public int SheetReads { get; private set; }
    public ClientLanguage Language => ClientLanguage.English;
    public GameData GameData => game;
    public ExcelModule Excel => game.Excel;
    public bool HasModifiedGameDataFiles => false;
    public ExcelSheet<T> GetExcelSheet<T>(ClientLanguage? language = null, string? name = null) where T : struct, IExcelRow<T>
    {
        SheetReads++;
        return game.GetExcelSheet<T>(Lumina.Data.Language.English, name)!;
    }
    public SubrowExcelSheet<T> GetSubrowExcelSheet<T>(ClientLanguage? language = null, string? name = null)
        where T : struct, IExcelSubrow<T> => throw new NotSupportedException();
    public FileResource? GetFile(string path) => throw new NotSupportedException();
    public T? GetFile<T>(string path) where T : FileResource => throw new NotSupportedException();
    public Task<T> GetFileAsync<T>(string path, CancellationToken cancellationToken = default) where T : FileResource => throw new NotSupportedException();
    public bool FileExists(string path) => throw new NotSupportedException();
}
