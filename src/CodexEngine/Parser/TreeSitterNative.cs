using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace CodexEngine.Parser;

public record TreeSitterNode(
    string Type,
    string Text,
    int StartLine,
    int StartColumn,
    int EndLine,
    int EndColumn,
    IReadOnlyList<TreeSitterNode> Children
)
{
    public virtual bool Equals(TreeSitterNode? other)
    {
        if (ReferenceEquals(null, other)) return false;
        if (ReferenceEquals(this, other)) return true;
        return Type == other.Type &&
               Text == other.Text &&
               StartLine == other.StartLine &&
               StartColumn == other.StartColumn &&
               EndLine == other.EndLine &&
               EndColumn == other.EndColumn;
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Type, Text, StartLine, EndLine);
    }
}

public enum TokenType
{
    Keyword,
    Identifier,
    StringLiteral,
    NumberLiteral,
    Operator,
    Punctuation,
    Decorator,
    Whitespace,
    Unknown
}

public record Token(
    TokenType Type,
    string Value,
    int Line,
    int Column
);

public static class TreeSitterNative
{
    private static bool _isNativeAvailable;
    private static string? _nativeLoadError;
    private static IntPtr _treeSitterDll = IntPtr.Zero;

    static TreeSitterNative()
    {
        TryLoadNativeLibraries();
    }

    public static bool IsNativeAvailable => _isNativeAvailable;
    public static string? NativeLoadError => _nativeLoadError;

    private static void TryLoadNativeLibraries()
    {
        try
        {
            string libName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "tree-sitter.dll" : "libtree-sitter.so";
            string libPath = Path.Combine(AppContext.BaseDirectory, "lib", libName);

            if (File.Exists(libPath) && NativeLibrary.TryLoad(libPath, out IntPtr handle))
            {
                _treeSitterDll = handle;
                _isNativeAvailable = true;
            }
            else if (NativeLibrary.TryLoad(libName, out handle))
            {
                _treeSitterDll = handle;
                _isNativeAvailable = true;
            }
            else
            {
                _isNativeAvailable = false;
                _nativeLoadError = $"Could not load unmanaged library '{libName}' from 'lib/' subdirectory or runtime paths.";
            }
        }
        catch (Exception ex)
        {
            _isNativeAvailable = false;
            _nativeLoadError = $"Tree-sitter native dynamic loading failed: {ex.Message}";
        }
    }

    public static TreeSitterNode Parse(string language, string codeContent)
    {
        if (string.IsNullOrEmpty(codeContent))
        {
            return new TreeSitterNode("module", string.Empty, 1, 0, 1, 0, Array.Empty<TreeSitterNode>());
        }

        var grammar = TreeSitterGrammarRegistry.Instance.ResolveByLanguageId(language);
        string resolvedLang = grammar?.LanguageId ?? language;
        string grammarName = grammar?.GrammarName ?? language;
        var routerResult = NativeFallbackRouter.Instance.Route(resolvedLang, grammarName, codeContent);
        return routerResult.AstRoot ?? new TreeSitterNode("translation_unit", codeContent, 1, 0, codeContent.Split('\n').Length, 0, Array.Empty<TreeSitterNode>());
    }

    public static List<NativeTreeSitterRuntime.QueryMatch> Query(string language, string codeContent, string queryPattern)
    {
        var grammar = TreeSitterGrammarRegistry.Instance.ResolveByLanguageId(language);
        string resolvedLang = grammar?.LanguageId ?? language;
        string grammarName = grammar?.GrammarName ?? language;
        return NativeTreeSitterRuntime.ExecuteQuery(resolvedLang, grammarName, codeContent, queryPattern);
    }

    public static TreeSitterNode ParseManaged(string language, string codeContent)
    {
        string langLower = (language ?? string.Empty).ToLowerInvariant();
        var tokens = Tokenize(codeContent);

        return langLower switch
        {
            "python" => ParsePython(tokens, codeContent),
            "typescript" or "javascript" => ParseTypeScript(tokens, codeContent),
            "rust" => ParseRust(tokens, codeContent),
            _ => ParseGeneric(codeContent)
        };
    }

    private static List<Token> Tokenize(string code)
    {
        var tokens = new List<Token>();
        int index = 0;
        int line = 1;
        int col = 0;

        var patterns = new (TokenType Type, string Regex)[]
        {
            (TokenType.Whitespace, @"^[ \t\r\n]+"),
            (TokenType.Decorator, @"^@[a-zA-Z_][a-zA-Z0-9_]*"),
            (TokenType.Keyword, @"^(def|class|if|else|elif|return|import|from|async|await|let|const|var|function|interface|type|fn|pub|unsafe|struct|enum|trait|impl)\b"),
            (TokenType.Identifier, @"^[a-zA-Z_][a-zA-Z0-9_]*"),
            (TokenType.StringLiteral, @"^(""[^""]*""|'[^']*'|`[^`]*`)"),
            (TokenType.NumberLiteral, @"^[0-9]+"),
            (TokenType.Operator, @"^(=|==|\+|-|\*|/|>|<|->)"),
            (TokenType.Punctuation, @"^(\(|\)|\[|\]|\{|\}|:|;|,|\.)")
        };

        while (index < code.Length)
        {
            string remaining = code.Substring(index);
            bool matched = false;

            foreach (var pattern in patterns)
            {
                var match = Regex.Match(remaining, pattern.Regex);
                if (match.Success)
                {
                    string val = match.Value;
                    if (pattern.Type != TokenType.Whitespace)
                    {
                        tokens.Add(new Token(pattern.Type, val, line, col));
                    }

                    // Update tracking
                    foreach (char c in val)
                    {
                        if (c == '\n')
                        {
                            line++;
                            col = 0;
                        }
                        else
                        {
                            col++;
                        }
                    }

                    index += val.Length;
                    matched = true;
                    break;
                }
            }

            if (!matched)
            {
                tokens.Add(new Token(TokenType.Unknown, code[index].ToString(), line, col));
                index++;
                col++;
            }
        }

        return tokens;
    }

    private static TreeSitterNode ParsePython(List<Token> tokens, string rawCode)
    {
        var children = new List<TreeSitterNode>();
        int idx = 0;

        while (idx < tokens.Count)
        {
            var tok = tokens[idx];

            if (tok.Type == TokenType.Decorator && tok.Value == "@dataclass")
            {
                children.Add(new TreeSitterNode("decorator", tok.Value, tok.Line, tok.Column, tok.Line, tok.Column + tok.Value.Length, Array.Empty<TreeSitterNode>()));
                idx++;
            }
            else if (tok.Type == TokenType.Keyword && (tok.Value == "def" || tok.Value == "async"))
            {
                bool isAsync = tok.Value == "async";
                if (isAsync && idx + 1 < tokens.Count && tokens[idx + 1].Value == "def")
                {
                    idx++;
                }

                if (idx + 1 < tokens.Count && tokens[idx + 1].Type == TokenType.Identifier)
                {
                    var fnNameTok = tokens[idx + 1];
                    var fnNameNode = new TreeSitterNode("identifier", fnNameTok.Value, fnNameTok.Line, fnNameTok.Column, fnNameTok.Line, fnNameTok.Column + fnNameTok.Value.Length, Array.Empty<TreeSitterNode>());
                    
                    children.Add(new TreeSitterNode(
                        isAsync ? "async_function_definition" : "function_definition",
                        fnNameTok.Value,
                        tok.Line,
                        tok.Column,
                        fnNameTok.Line,
                        fnNameTok.Column + fnNameTok.Value.Length,
                        new[] { fnNameNode }
                    ));
                    idx++; // Skip identifier so it is not processed as a call expression
                }
                idx++;
            }
            else if (tok.Type == TokenType.Keyword && (tok.Value == "import" || tok.Value == "from"))
            {
                children.Add(new TreeSitterNode("import_statement", tok.Value, tok.Line, tok.Column, tok.Line, tok.Column + tok.Value.Length, Array.Empty<TreeSitterNode>()));
                idx++;
            }
            else if (tok.Type == TokenType.StringLiteral)
            {
                children.Add(new TreeSitterNode("string_literal", tok.Value, tok.Line, tok.Column, tok.Line, tok.Column + tok.Value.Length, Array.Empty<TreeSitterNode>()));
                idx++;
            }
            else if (tok.Type == TokenType.Identifier && idx + 1 < tokens.Count && tokens[idx + 1].Value == "(")
            {
                var idNode = new TreeSitterNode("identifier", tok.Value, tok.Line, tok.Column, tok.Line, tok.Column + tok.Value.Length, Array.Empty<TreeSitterNode>());
                children.Add(new TreeSitterNode("call_expression", tok.Value, tok.Line, tok.Column, tok.Line, tok.Column + tok.Value.Length, new[] { idNode }));
                idx++;
            }
            else
            {
                idx++;
            }
        }

        var lines = rawCode.Split('\n');
        return new TreeSitterNode("module", rawCode, 1, 0, lines.Length, lines[^1].Length, children);
    }

    private static TreeSitterNode ParseTypeScript(List<Token> tokens, string rawCode)
    {
        var children = new List<TreeSitterNode>();
        int idx = 0;

        while (idx < tokens.Count)
        {
            var tok = tokens[idx];

            if (tok.Type == TokenType.Keyword && tok.Value == "interface")
            {
                if (idx + 1 < tokens.Count && tokens[idx + 1].Type == TokenType.Identifier)
                {
                    var nameTok = tokens[idx + 1];
                    children.Add(new TreeSitterNode("interface_declaration", nameTok.Value, tok.Line, tok.Column, nameTok.Line, nameTok.Column + nameTok.Value.Length, Array.Empty<TreeSitterNode>()));
                }
                idx++;
            }
            else if (tok.Type == TokenType.Keyword && tok.Value == "type")
            {
                if (idx + 1 < tokens.Count && tokens[idx + 1].Type == TokenType.Identifier)
                {
                    var nameTok = tokens[idx + 1];
                    children.Add(new TreeSitterNode("type_alias_declaration", nameTok.Value, tok.Line, tok.Column, nameTok.Line, nameTok.Column + nameTok.Value.Length, Array.Empty<TreeSitterNode>()));
                }
                idx++;
            }
            else if (tok.Type == TokenType.Keyword && (tok.Value == "async" || tok.Value == "await"))
            {
                children.Add(new TreeSitterNode(tok.Value == "async" ? "async_function" : "await_expression", tok.Value, tok.Line, tok.Column, tok.Line, tok.Column + tok.Value.Length, Array.Empty<TreeSitterNode>()));
                idx++;
            }
            else if (tok.Type == TokenType.StringLiteral)
            {
                children.Add(new TreeSitterNode("string_literal", tok.Value, tok.Line, tok.Column, tok.Line, tok.Column + tok.Value.Length, Array.Empty<TreeSitterNode>()));
                idx++;
            }
            else
            {
                idx++;
            }
        }

        var lines = rawCode.Split('\n');
        return new TreeSitterNode("program", rawCode, 1, 0, lines.Length, lines[^1].Length, children);
    }

    private static TreeSitterNode ParseRust(List<Token> tokens, string rawCode)
    {
        var children = new List<TreeSitterNode>();
        int idx = 0;

        while (idx < tokens.Count)
        {
            var tok = tokens[idx];

            if (tok.Type == TokenType.Keyword && tok.Value == "unsafe")
            {
                children.Add(new TreeSitterNode("unsafe_block", tok.Value, tok.Line, tok.Column, tok.Line, tok.Column + tok.Value.Length, Array.Empty<TreeSitterNode>()));
                idx++;
            }
            else if (tok.Type == TokenType.Keyword && tok.Value == "async")
            {
                children.Add(new TreeSitterNode("tokio_attribute", tok.Value, tok.Line, tok.Column, tok.Line, tok.Column + tok.Value.Length, Array.Empty<TreeSitterNode>()));
                idx++;
            }
            else if (tok.Type == TokenType.StringLiteral)
            {
                children.Add(new TreeSitterNode("string_literal", tok.Value, tok.Line, tok.Column, tok.Line, tok.Column + tok.Value.Length, Array.Empty<TreeSitterNode>()));
                idx++;
            }
            else
            {
                idx++;
            }
        }

        var lines = rawCode.Split('\n');
        return new TreeSitterNode("source_file", rawCode, 1, 0, lines.Length, lines[^1].Length, children);
    }

    private static TreeSitterNode ParseGeneric(string rawCode)
    {
        var lines = rawCode.Split('\n');
        return new TreeSitterNode("translation_unit", rawCode, 1, 0, lines.Length, lines[^1].Length, Array.Empty<TreeSitterNode>());
    }
}
