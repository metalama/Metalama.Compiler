using System.Text.RegularExpressions;

// Exercises the GeneratedRegex source generator, which ships in packs/Microsoft.NETCore.App.Ref/<version>/analyzers.
// If the generator fails to load (#239), the partial method below has no implementation and the program does not compile.

Console.WriteLine( $"Match: {RegexHelpers.Number().Match( "abc 42 def" ).Value}" );

internal static partial class RegexHelpers
{
    [GeneratedRegex( @"\d+" )]
    public static partial Regex Number();
}
