using System.Text;

namespace Benday.CommandsFramework;

/// <summary>
/// Implementation of ITextOutputProvider that wraps a StringBuilder.
/// This is helpful for checking output during unit testing or
/// for implementing a user interface that could call this command
/// </summary>
/// <remarks>
/// The three channels are captured separately as well as together. GetOutput() returns
/// everything in the order it was written, which is what a console shows and what most
/// tests want; GetResultOutput() returns just the payload, so a test can assert on what
/// the command produced without the chatter around it.
/// </remarks>
public class StringBuilderTextOutputProvider : ITextOutputProvider
{
    public StringBuilderTextOutputProvider()
    {
        _Instance = new StringBuilder();
        _Result = new StringBuilder();
        _Status = new StringBuilder();
        _Error = new StringBuilder();
    }

    /// <summary>
    /// How wide the captured output is treated as being, for wrapping. Settable so a test can
    /// pin the wrapping rather than depending on the terminal that happens to be running it.
    /// </summary>
    public int Width { get; set; } = CommandFrameworkConstants.DefaultOutputWidth;

    private StringBuilder _Instance;
    private StringBuilder _Result;
    private StringBuilder _Status;
    private StringBuilder _Error;

    /// <summary>
    /// Write a line of text
    /// </summary>
    /// <param name="line"></param>
    public void WriteLine(string line)
    {
        _Instance.AppendLine(line);
        _Result.AppendLine(line);
    }

    /// <summary>
    /// Get everything that has been written, on all three channels, in the order it was
    /// written.
    /// </summary>
    /// <returns></returns>
    public string GetOutput()
    {
        return _Instance.ToString();
    }

    /// <summary>
    /// Get only what the command produced as its result -- what would have gone to stdout.
    /// </summary>
    public string GetResultOutput()
    {
        return _Result.ToString();
    }

    /// <summary>
    /// Get only the commentary about the work -- what would have gone to stderr via
    /// WriteStatus().
    /// </summary>
    public string GetStatusOutput()
    {
        return _Status.ToString();
    }

    /// <summary>
    /// Get only the error messages -- what would have gone to stderr via WriteError().
    /// </summary>
    public string GetErrorOutput()
    {
        return _Error.ToString();
    }

    /// <summary>
    /// Write a new line
    /// </summary>
    public void WriteLine()
    {
        _Instance.AppendLine();
        _Result.AppendLine();
    }

    public void Write(string message)
    {
        _Instance.Append(message);
        _Result.Append(message);
    }

    /// <summary>
    /// Write a line of commentary about the work.
    /// </summary>
    /// <param name="line">Text to write</param>
    public void WriteStatus(string line)
    {
        _Instance.AppendLine(line);
        _Status.AppendLine(line);
    }

    /// <summary>
    /// Write an error message.
    /// </summary>
    /// <param name="line">Text to write</param>
    public void WriteError(string line)
    {
        _Instance.AppendLine(line);
        _Error.AppendLine(line);
    }

    /// <summary>
    /// Every progress report, in order, so a test can assert on what a command reported
    /// rather than on how it happened to be drawn.
    /// </summary>
    public List<CommandProgress> ProgressReports { get; } = new();

    /// <summary>
    /// Record a progress report. It is also written to the status channel, so output that is
    /// read as text still reads sensibly.
    /// </summary>
    /// <param name="progress">The report</param>
    public void ReportProgress(CommandProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress, nameof(progress));

        ProgressReports.Add(progress);

        WriteStatus(progress.ToString());
    }

    /// <summary>
    /// Every table, in order, so a test can assert on the rows a command produced rather
    /// than on how they were padded.
    /// </summary>
    public List<DataFormatting.CommandTable> Tables { get; } = new();

    /// <summary>
    /// Record a table. It is also written to the result channel as text, so output that is
    /// read as text is what a console would have shown.
    /// </summary>
    /// <param name="table">The table</param>
    public void WriteTable(DataFormatting.CommandTable table)
    {
        ArgumentNullException.ThrowIfNull(table, nameof(table));

        Tables.Add(table);

        WriteLine(table.ToText());
    }
}
