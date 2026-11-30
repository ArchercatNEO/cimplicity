/// <summary>
/// Serialized into compile_commands.json for better LSP management.
/// </summary>
public class CompileCommand
{
    public required string Command { get; set; }
    public required string Directory { get; set; }
    public required string File { get; set; }
    public required string Output { get; set; }
}