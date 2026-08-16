using System;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Parser;

// ─── Universal Node Kind ──────────────────────────────────────────────────────
// Grammar-independent semantic concepts.
// Native node type is always preserved in NativeNodeType for provenance.

public enum UniversalNodeKind
{
    // File-level
    Module,
    Program,
    SourceFile,
    TranslationUnit,

    // Declarations
    Function,
    AsyncFunction,
    Class,
    Interface,
    Struct,
    Enum,
    EnumVariant,
    Trait,
    Impl,
    Type,          // type alias
    Namespace,

    // Members
    Method,
    Constructor,
    Field,
    Property,
    Parameter,

    // Statements
    VariableDeclaration,
    Assignment,
    Return,
    Yield,
    If,
    ElseIf,
    Else,
    Match,
    MatchArm,
    While,
    For,
    Loop,
    Break,
    Continue,
    Try,
    Catch,
    Finally,
    Throw,
    With,
    Delete,

    // Expressions
    Call,
    AwaitCall,
    BinaryExpression,
    UnaryExpression,
    IndexExpression,
    MemberAccess,
    Cast,
    Closure,
    Lambda,

    // Imports
    Import,
    Export,
    Using,
    Require,

    // Literals
    StringLiteral,
    NumberLiteral,
    BoolLiteral,
    NullLiteral,
    ArrayLiteral,
    ObjectLiteral,

    // Type annotations
    TypeAnnotation,
    GenericType,

    // Special
    Decorator,
    Attribute,
    Macro,
    UnsafeBlock,
    Identifier,
    Comment,

    // Unknown / unmapped
    Unknown
}

// ─── Normalized AST Node ──────────────────────────────────────────────────────

public record NormalizedAstNode(
    UniversalNodeKind Kind,
    string NativeNodeType,        // Original node type from the grammar
    string Language,
    string Name,                  // Best-effort name extraction
    string SourceText,
    int StartLine,
    int StartColumn,
    int EndLine,
    int EndColumn,
    IReadOnlyList<NormalizedAstNode> Children,
    string? TypeAnnotation = null,
    string? ExtraDetail = null
);

// ─── Normalization Engine ─────────────────────────────────────────────────────

/// <summary>
/// Maps per-grammar native node type strings → UniversalNodeKind.
///
/// Each language has its own mapping dictionary.
/// Unknown node types are mapped to UniversalNodeKind.Unknown — never discarded.
/// Native type is always preserved in NormalizedAstNode.NativeNodeType.
/// </summary>
public class UniversalAstNormalizer
{
    private static readonly Dictionary<string, Dictionary<string, UniversalNodeKind>> _languageMaps
        = new(StringComparer.OrdinalIgnoreCase);

    static UniversalAstNormalizer()
    {
        RegisterPython();
        RegisterTypeScript();
        RegisterJavaScript();
        RegisterRust();
        RegisterCSharp();
        RegisterGo();
        RegisterJava();
        RegisterCpp();
        RegisterC();
        RegisterRuby();
        RegisterSwift();
        RegisterKotlin();
        RegisterHaskell();
        RegisterElixir();
        RegisterScala();
        RegisterLua();
        RegisterBash();
        RegisterPhp();
        RegisterOcaml();
        RegisterZig();
        RegisterDart();
        RegisterGroovy();
        RegisterPerl();
        RegisterR();
        RegisterSql();
        RegisterHtml();
        RegisterCss();
        RegisterJson();
        RegisterYaml();
        RegisterToml();
        RegisterMarkdown();
        RegisterProtobuf();
        RegisterSolidity();
    }

    // ─── Per-Language Mapping Registration ───────────────────────────────────

    private static void RegisterPython() => Register("python", new()
    {
        ["module"]                      = UniversalNodeKind.Module,
        ["function_definition"]         = UniversalNodeKind.Function,
        ["async_function_definition"]   = UniversalNodeKind.AsyncFunction,
        ["class_definition"]            = UniversalNodeKind.Class,
        ["decorated_definition"]        = UniversalNodeKind.Decorator,
        ["import_statement"]            = UniversalNodeKind.Import,
        ["import_from_statement"]       = UniversalNodeKind.Import,
        ["assignment"]                  = UniversalNodeKind.Assignment,
        ["augmented_assignment"]        = UniversalNodeKind.Assignment,
        ["return_statement"]            = UniversalNodeKind.Return,
        ["yield"]                       = UniversalNodeKind.Yield,
        ["if_statement"]                = UniversalNodeKind.If,
        ["elif_clause"]                 = UniversalNodeKind.ElseIf,
        ["else_clause"]                 = UniversalNodeKind.Else,
        ["while_statement"]             = UniversalNodeKind.While,
        ["for_statement"]               = UniversalNodeKind.For,
        ["try_statement"]               = UniversalNodeKind.Try,
        ["except_clause"]               = UniversalNodeKind.Catch,
        ["finally_clause"]              = UniversalNodeKind.Finally,
        ["raise_statement"]             = UniversalNodeKind.Throw,
        ["with_statement"]              = UniversalNodeKind.With,
        ["call"]                        = UniversalNodeKind.Call,
        ["await"]                       = UniversalNodeKind.AwaitCall,
        ["lambda"]                      = UniversalNodeKind.Lambda,
        ["parameters"]                  = UniversalNodeKind.Parameter,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["string"]                      = UniversalNodeKind.StringLiteral,
        ["integer"]                     = UniversalNodeKind.NumberLiteral,
        ["type_annotation"]             = UniversalNodeKind.TypeAnnotation,
        ["decorator"]                   = UniversalNodeKind.Decorator,
    });

    private static void RegisterTypeScript() => Register("typescript", new()
    {
        ["program"]                     = UniversalNodeKind.Program,
        ["function_declaration"]        = UniversalNodeKind.Function,
        ["async_function_declaration"]  = UniversalNodeKind.AsyncFunction,
        ["function_expression"]         = UniversalNodeKind.Function,
        ["arrow_function"]              = UniversalNodeKind.Lambda,
        ["class_declaration"]           = UniversalNodeKind.Class,
        ["interface_declaration"]       = UniversalNodeKind.Interface,
        ["type_alias_declaration"]      = UniversalNodeKind.Type,
        ["enum_declaration"]            = UniversalNodeKind.Enum,
        ["namespace_import"]            = UniversalNodeKind.Namespace,
        ["import_statement"]            = UniversalNodeKind.Import,
        ["import_declaration"]          = UniversalNodeKind.Import,
        ["export_statement"]            = UniversalNodeKind.Export,
        ["variable_declaration"]        = UniversalNodeKind.VariableDeclaration,
        ["lexical_declaration"]         = UniversalNodeKind.VariableDeclaration,
        ["assignment_expression"]       = UniversalNodeKind.Assignment,
        ["return_statement"]            = UniversalNodeKind.Return,
        ["if_statement"]                = UniversalNodeKind.If,
        ["else_clause"]                 = UniversalNodeKind.Else,
        ["while_statement"]             = UniversalNodeKind.While,
        ["for_statement"]               = UniversalNodeKind.For,
        ["for_in_statement"]            = UniversalNodeKind.For,
        ["try_statement"]               = UniversalNodeKind.Try,
        ["catch_clause"]                = UniversalNodeKind.Catch,
        ["finally_clause"]              = UniversalNodeKind.Finally,
        ["throw_statement"]             = UniversalNodeKind.Throw,
        ["call_expression"]             = UniversalNodeKind.Call,
        ["await_expression"]            = UniversalNodeKind.AwaitCall,
        ["switch_statement"]            = UniversalNodeKind.Match,
        ["method_definition"]           = UniversalNodeKind.Method,
        ["property_signature"]          = UniversalNodeKind.Property,
        ["formal_parameters"]           = UniversalNodeKind.Parameter,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["string"]                      = UniversalNodeKind.StringLiteral,
        ["number"]                      = UniversalNodeKind.NumberLiteral,
        ["type_annotation"]             = UniversalNodeKind.TypeAnnotation,
        ["generic_type"]                = UniversalNodeKind.GenericType,
        ["decorator"]                   = UniversalNodeKind.Decorator,
    });

    private static void RegisterJavaScript() => Register("javascript",
        _languageMaps["typescript"]); // JS shares TS grammar node types

    private static void RegisterRust() => Register("rust", new()
    {
        ["source_file"]                 = UniversalNodeKind.SourceFile,
        ["function_item"]               = UniversalNodeKind.Function,
        ["async_function"]              = UniversalNodeKind.AsyncFunction,
        ["closure_expression"]          = UniversalNodeKind.Closure,
        ["struct_item"]                 = UniversalNodeKind.Struct,
        ["enum_item"]                   = UniversalNodeKind.Enum,
        ["enum_variant"]                = UniversalNodeKind.EnumVariant,
        ["trait_item"]                  = UniversalNodeKind.Trait,
        ["impl_item"]                   = UniversalNodeKind.Impl,
        ["type_item"]                   = UniversalNodeKind.Type,
        ["use_declaration"]             = UniversalNodeKind.Import,
        ["mod_item"]                    = UniversalNodeKind.Namespace,
        ["let_declaration"]             = UniversalNodeKind.VariableDeclaration,
        ["assignment_expression"]       = UniversalNodeKind.Assignment,
        ["return_expression"]           = UniversalNodeKind.Return,
        ["if_expression"]               = UniversalNodeKind.If,
        ["else_clause"]                 = UniversalNodeKind.Else,
        ["while_expression"]            = UniversalNodeKind.While,
        ["for_expression"]              = UniversalNodeKind.For,
        ["loop_expression"]             = UniversalNodeKind.Loop,
        ["match_expression"]            = UniversalNodeKind.Match,
        ["match_arm"]                   = UniversalNodeKind.MatchArm,
        ["call_expression"]             = UniversalNodeKind.Call,
        ["await_expression"]            = UniversalNodeKind.AwaitCall,
        ["unsafe_block"]                = UniversalNodeKind.UnsafeBlock,
        ["attribute_item"]              = UniversalNodeKind.Attribute,
        ["macro_invocation"]            = UniversalNodeKind.Macro,
        ["parameters"]                  = UniversalNodeKind.Parameter,
        ["field_declaration"]           = UniversalNodeKind.Field,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["string_literal"]              = UniversalNodeKind.StringLiteral,
        ["integer_literal"]             = UniversalNodeKind.NumberLiteral,
        ["type_identifier"]             = UniversalNodeKind.TypeAnnotation,
        ["generic_type"]                = UniversalNodeKind.GenericType,
    });

    private static void RegisterCSharp() => Register("csharp", new()
    {
        ["compilation_unit"]            = UniversalNodeKind.Module,
        ["namespace_declaration"]       = UniversalNodeKind.Namespace,
        ["class_declaration"]           = UniversalNodeKind.Class,
        ["interface_declaration"]       = UniversalNodeKind.Interface,
        ["struct_declaration"]          = UniversalNodeKind.Struct,
        ["enum_declaration"]            = UniversalNodeKind.Enum,
        ["record_declaration"]          = UniversalNodeKind.Class,
        ["method_declaration"]          = UniversalNodeKind.Method,
        ["constructor_declaration"]     = UniversalNodeKind.Constructor,
        ["property_declaration"]        = UniversalNodeKind.Property,
        ["field_declaration"]           = UniversalNodeKind.Field,
        ["parameter"]                   = UniversalNodeKind.Parameter,
        ["local_declaration_statement"] = UniversalNodeKind.VariableDeclaration,
        ["assignment_expression"]       = UniversalNodeKind.Assignment,
        ["return_statement"]            = UniversalNodeKind.Return,
        ["if_statement"]                = UniversalNodeKind.If,
        ["else_clause"]                 = UniversalNodeKind.Else,
        ["while_statement"]             = UniversalNodeKind.While,
        ["for_statement"]               = UniversalNodeKind.For,
        ["foreach_statement"]           = UniversalNodeKind.For,
        ["try_statement"]               = UniversalNodeKind.Try,
        ["catch_clause"]                = UniversalNodeKind.Catch,
        ["finally_clause"]              = UniversalNodeKind.Finally,
        ["throw_statement"]             = UniversalNodeKind.Throw,
        ["invocation_expression"]       = UniversalNodeKind.Call,
        ["await_expression"]            = UniversalNodeKind.AwaitCall,
        ["switch_statement"]            = UniversalNodeKind.Match,
        ["switch_expression"]           = UniversalNodeKind.Match,
        ["using_directive"]             = UniversalNodeKind.Import,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["string_literal"]              = UniversalNodeKind.StringLiteral,
        ["integer_literal"]             = UniversalNodeKind.NumberLiteral,
        ["generic_name"]                = UniversalNodeKind.GenericType,
        ["attribute"]                   = UniversalNodeKind.Attribute,
        ["lambda_expression"]           = UniversalNodeKind.Lambda,
        ["anonymous_method_expression"] = UniversalNodeKind.Lambda,
    });

    private static void RegisterGo() => Register("go", new()
    {
        ["source_file"]                 = UniversalNodeKind.SourceFile,
        ["package_clause"]              = UniversalNodeKind.Namespace,
        ["import_declaration"]          = UniversalNodeKind.Import,
        ["function_declaration"]        = UniversalNodeKind.Function,
        ["method_declaration"]          = UniversalNodeKind.Method,
        ["type_declaration"]            = UniversalNodeKind.Type,
        ["struct_type"]                 = UniversalNodeKind.Struct,
        ["interface_type"]              = UniversalNodeKind.Interface,
        ["var_declaration"]             = UniversalNodeKind.VariableDeclaration,
        ["short_var_declaration"]       = UniversalNodeKind.VariableDeclaration,
        ["assignment_statement"]        = UniversalNodeKind.Assignment,
        ["return_statement"]            = UniversalNodeKind.Return,
        ["if_statement"]                = UniversalNodeKind.If,
        ["for_statement"]               = UniversalNodeKind.For,
        ["switch_statement"]            = UniversalNodeKind.Match,
        ["select_statement"]            = UniversalNodeKind.Match,
        ["call_expression"]             = UniversalNodeKind.Call,
        ["go_statement"]                = UniversalNodeKind.AsyncFunction,
        ["defer_statement"]             = UniversalNodeKind.Try,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["interpreted_string_literal"]  = UniversalNodeKind.StringLiteral,
        ["int_literal"]                 = UniversalNodeKind.NumberLiteral,
    });

    private static void RegisterJava() => Register("java", new()
    {
        ["program"]                     = UniversalNodeKind.Program,
        ["package_declaration"]         = UniversalNodeKind.Namespace,
        ["import_declaration"]          = UniversalNodeKind.Import,
        ["class_declaration"]           = UniversalNodeKind.Class,
        ["interface_declaration"]       = UniversalNodeKind.Interface,
        ["enum_declaration"]            = UniversalNodeKind.Enum,
        ["method_declaration"]          = UniversalNodeKind.Method,
        ["constructor_declaration"]     = UniversalNodeKind.Constructor,
        ["field_declaration"]           = UniversalNodeKind.Field,
        ["formal_parameter"]            = UniversalNodeKind.Parameter,
        ["local_variable_declaration"]  = UniversalNodeKind.VariableDeclaration,
        ["assignment_expression"]       = UniversalNodeKind.Assignment,
        ["return_statement"]            = UniversalNodeKind.Return,
        ["if_statement"]                = UniversalNodeKind.If,
        ["for_statement"]               = UniversalNodeKind.For,
        ["enhanced_for_statement"]      = UniversalNodeKind.For,
        ["while_statement"]             = UniversalNodeKind.While,
        ["try_statement"]               = UniversalNodeKind.Try,
        ["catch_clause"]                = UniversalNodeKind.Catch,
        ["finally_clause"]              = UniversalNodeKind.Finally,
        ["throw_statement"]             = UniversalNodeKind.Throw,
        ["method_invocation"]           = UniversalNodeKind.Call,
        ["switch_expression"]           = UniversalNodeKind.Match,
        ["lambda_expression"]           = UniversalNodeKind.Lambda,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["string_literal"]              = UniversalNodeKind.StringLiteral,
        ["decimal_integer_literal"]     = UniversalNodeKind.NumberLiteral,
        ["annotation"]                  = UniversalNodeKind.Attribute,
    });

    private static void RegisterCpp() => Register("cpp", new()
    {
        ["translation_unit"]            = UniversalNodeKind.TranslationUnit,
        ["function_definition"]         = UniversalNodeKind.Function,
        ["class_specifier"]             = UniversalNodeKind.Class,
        ["struct_specifier"]            = UniversalNodeKind.Struct,
        ["enum_specifier"]              = UniversalNodeKind.Enum,
        ["namespace_definition"]        = UniversalNodeKind.Namespace,
        ["preproc_include"]             = UniversalNodeKind.Import,
        ["using_declaration"]           = UniversalNodeKind.Using,
        ["declaration"]                 = UniversalNodeKind.VariableDeclaration,
        ["assignment_expression"]       = UniversalNodeKind.Assignment,
        ["return_statement"]            = UniversalNodeKind.Return,
        ["if_statement"]                = UniversalNodeKind.If,
        ["while_statement"]             = UniversalNodeKind.While,
        ["for_statement"]               = UniversalNodeKind.For,
        ["try_statement"]               = UniversalNodeKind.Try,
        ["throw_statement"]             = UniversalNodeKind.Throw,
        ["call_expression"]             = UniversalNodeKind.Call,
        ["lambda_expression"]           = UniversalNodeKind.Lambda,
        ["template_declaration"]        = UniversalNodeKind.GenericType,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["string_literal"]              = UniversalNodeKind.StringLiteral,
        ["number_literal"]              = UniversalNodeKind.NumberLiteral,
    });

    private static void RegisterC() => Register("c", new()
    {
        ["translation_unit"]            = UniversalNodeKind.TranslationUnit,
        ["function_definition"]         = UniversalNodeKind.Function,
        ["struct_specifier"]            = UniversalNodeKind.Struct,
        ["enum_specifier"]              = UniversalNodeKind.Enum,
        ["preproc_include"]             = UniversalNodeKind.Import,
        ["declaration"]                 = UniversalNodeKind.VariableDeclaration,
        ["assignment_expression"]       = UniversalNodeKind.Assignment,
        ["return_statement"]            = UniversalNodeKind.Return,
        ["if_statement"]                = UniversalNodeKind.If,
        ["while_statement"]             = UniversalNodeKind.While,
        ["for_statement"]               = UniversalNodeKind.For,
        ["call_expression"]             = UniversalNodeKind.Call,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["string_literal"]              = UniversalNodeKind.StringLiteral,
        ["number_literal"]              = UniversalNodeKind.NumberLiteral,
    });

    private static void RegisterRuby() => Register("ruby", new()
    {
        ["program"]                     = UniversalNodeKind.Program,
        ["method"]                      = UniversalNodeKind.Method,
        ["class"]                       = UniversalNodeKind.Class,
        ["module"]                      = UniversalNodeKind.Module,
        ["require"]                     = UniversalNodeKind.Import,
        ["assignment"]                  = UniversalNodeKind.Assignment,
        ["return"]                      = UniversalNodeKind.Return,
        ["if"]                          = UniversalNodeKind.If,
        ["while"]                       = UniversalNodeKind.While,
        ["for"]                         = UniversalNodeKind.For,
        ["call"]                        = UniversalNodeKind.Call,
        ["block"]                       = UniversalNodeKind.Closure,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["string"]                      = UniversalNodeKind.StringLiteral,
        ["integer"]                     = UniversalNodeKind.NumberLiteral,
    });

    private static void RegisterSwift() => Register("swift", new()
    {
        ["source_file"]                 = UniversalNodeKind.SourceFile,
        ["function_declaration"]        = UniversalNodeKind.Function,
        ["class_declaration"]           = UniversalNodeKind.Class,
        ["protocol_declaration"]        = UniversalNodeKind.Interface,
        ["struct_declaration"]          = UniversalNodeKind.Struct,
        ["enum_declaration"]            = UniversalNodeKind.Enum,
        ["import_declaration"]          = UniversalNodeKind.Import,
        ["variable_declaration"]        = UniversalNodeKind.VariableDeclaration,
        ["assignment"]                  = UniversalNodeKind.Assignment,
        ["return_statement"]            = UniversalNodeKind.Return,
        ["if_statement"]                = UniversalNodeKind.If,
        ["while_statement"]             = UniversalNodeKind.While,
        ["for_in_statement"]            = UniversalNodeKind.For,
        ["switch_statement"]            = UniversalNodeKind.Match,
        ["call_expression"]             = UniversalNodeKind.Call,
        ["closure_expression"]          = UniversalNodeKind.Closure,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["string_literal"]              = UniversalNodeKind.StringLiteral,
        ["integer_literal"]             = UniversalNodeKind.NumberLiteral,
        ["attribute"]                   = UniversalNodeKind.Attribute,
    });

    private static void RegisterKotlin() => Register("kotlin", new()
    {
        ["source_file"]                 = UniversalNodeKind.SourceFile,
        ["function_declaration"]        = UniversalNodeKind.Function,
        ["class_declaration"]           = UniversalNodeKind.Class,
        ["interface_declaration"]       = UniversalNodeKind.Interface,
        ["object_declaration"]          = UniversalNodeKind.Class,
        ["import_list"]                 = UniversalNodeKind.Import,
        ["property_declaration"]        = UniversalNodeKind.VariableDeclaration,
        ["assignment"]                  = UniversalNodeKind.Assignment,
        ["return"]                      = UniversalNodeKind.Return,
        ["if_expression"]               = UniversalNodeKind.If,
        ["when_expression"]             = UniversalNodeKind.Match,
        ["for_statement"]               = UniversalNodeKind.For,
        ["while_statement"]             = UniversalNodeKind.While,
        ["try_expression"]              = UniversalNodeKind.Try,
        ["call_expression"]             = UniversalNodeKind.Call,
        ["lambda_literal"]              = UniversalNodeKind.Lambda,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["string_literal"]              = UniversalNodeKind.StringLiteral,
        ["integer_literal"]             = UniversalNodeKind.NumberLiteral,
        ["annotation"]                  = UniversalNodeKind.Attribute,
    });

    private static void RegisterHaskell() => Register("haskell", new()
    {
        ["haskell"]                     = UniversalNodeKind.Module,
        ["function"]                    = UniversalNodeKind.Function,
        ["data_declaration"]            = UniversalNodeKind.Enum,
        ["type_class_declaration"]      = UniversalNodeKind.Interface,
        ["import"]                      = UniversalNodeKind.Import,
        ["bind"]                        = UniversalNodeKind.Assignment,
        ["application"]                 = UniversalNodeKind.Call,
        ["lambda"]                      = UniversalNodeKind.Lambda,
        ["case_expression"]             = UniversalNodeKind.Match,
        ["variable"]                    = UniversalNodeKind.Identifier,
        ["string"]                      = UniversalNodeKind.StringLiteral,
        ["integer"]                     = UniversalNodeKind.NumberLiteral,
    });

    private static void RegisterElixir() => Register("elixir", new()
    {
        ["source"]                      = UniversalNodeKind.SourceFile,
        ["def"]                         = UniversalNodeKind.Function,
        ["defmodule"]                   = UniversalNodeKind.Module,
        ["defp"]                        = UniversalNodeKind.Function,
        ["alias"]                       = UniversalNodeKind.Import,
        ["import"]                      = UniversalNodeKind.Import,
        ["require"]                     = UniversalNodeKind.Import,
        ["use"]                         = UniversalNodeKind.Using,
        ["match_operator"]              = UniversalNodeKind.Assignment,
        ["call"]                        = UniversalNodeKind.Call,
        ["case"]                        = UniversalNodeKind.Match,
        ["cond"]                        = UniversalNodeKind.Match,
        ["if"]                          = UniversalNodeKind.If,
        ["fn"]                          = UniversalNodeKind.Lambda,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["string"]                      = UniversalNodeKind.StringLiteral,
        ["integer"]                     = UniversalNodeKind.NumberLiteral,
    });

    private static void RegisterScala() => Register("scala", new()
    {
        ["compilation_unit"]            = UniversalNodeKind.Module,
        ["function_definition"]         = UniversalNodeKind.Function,
        ["class_definition"]            = UniversalNodeKind.Class,
        ["trait_definition"]            = UniversalNodeKind.Trait,
        ["object_definition"]           = UniversalNodeKind.Class,
        ["import_declaration"]          = UniversalNodeKind.Import,
        ["val_definition"]              = UniversalNodeKind.VariableDeclaration,
        ["var_definition"]              = UniversalNodeKind.VariableDeclaration,
        ["assignment"]                  = UniversalNodeKind.Assignment,
        ["return_expression"]           = UniversalNodeKind.Return,
        ["if_expression"]               = UniversalNodeKind.If,
        ["match_expression"]            = UniversalNodeKind.Match,
        ["for_comprehension"]           = UniversalNodeKind.For,
        ["while_expression"]            = UniversalNodeKind.While,
        ["call_expression"]             = UniversalNodeKind.Call,
        ["lambda"]                      = UniversalNodeKind.Lambda,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["string"]                      = UniversalNodeKind.StringLiteral,
        ["integer"]                     = UniversalNodeKind.NumberLiteral,
        ["annotation"]                  = UniversalNodeKind.Attribute,
    });

    private static void RegisterLua() => Register("lua", new()
    {
        ["chunk"]                       = UniversalNodeKind.Module,
        ["function_declaration"]        = UniversalNodeKind.Function,
        ["local_function"]              = UniversalNodeKind.Function,
        ["function_definition"]         = UniversalNodeKind.Function,
        ["assignment_statement"]        = UniversalNodeKind.Assignment,
        ["local_declaration"]           = UniversalNodeKind.VariableDeclaration,
        ["return_statement"]            = UniversalNodeKind.Return,
        ["if_statement"]                = UniversalNodeKind.If,
        ["while_statement"]             = UniversalNodeKind.While,
        ["for_statement"]               = UniversalNodeKind.For,
        ["function_call"]               = UniversalNodeKind.Call,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["string"]                      = UniversalNodeKind.StringLiteral,
        ["number"]                      = UniversalNodeKind.NumberLiteral,
    });

    private static void RegisterBash() => Register("bash", new()
    {
        ["program"]                     = UniversalNodeKind.Program,
        ["function_definition"]         = UniversalNodeKind.Function,
        ["if_statement"]                = UniversalNodeKind.If,
        ["while_statement"]             = UniversalNodeKind.While,
        ["for_statement"]               = UniversalNodeKind.For,
        ["case_statement"]              = UniversalNodeKind.Match,
        ["command"]                     = UniversalNodeKind.Call,
        ["variable_assignment"]         = UniversalNodeKind.Assignment,
        ["source_command"]              = UniversalNodeKind.Import,
        ["variable_name"]               = UniversalNodeKind.Identifier,
        ["string"]                      = UniversalNodeKind.StringLiteral,
        ["number"]                      = UniversalNodeKind.NumberLiteral,
    });

    private static void RegisterPhp() => Register("php", new()
    {
        ["program"]                     = UniversalNodeKind.Program,
        ["function_definition"]         = UniversalNodeKind.Function,
        ["method_declaration"]          = UniversalNodeKind.Method,
        ["class_declaration"]           = UniversalNodeKind.Class,
        ["interface_declaration"]       = UniversalNodeKind.Interface,
        ["use_declaration"]             = UniversalNodeKind.Import,
        ["include_expression"]          = UniversalNodeKind.Import,
        ["require_expression"]          = UniversalNodeKind.Import,
        ["assignment_expression"]       = UniversalNodeKind.Assignment,
        ["return_statement"]            = UniversalNodeKind.Return,
        ["if_statement"]                = UniversalNodeKind.If,
        ["while_statement"]             = UniversalNodeKind.While,
        ["for_statement"]               = UniversalNodeKind.For,
        ["foreach_statement"]           = UniversalNodeKind.For,
        ["try_statement"]               = UniversalNodeKind.Try,
        ["catch_clause"]                = UniversalNodeKind.Catch,
        ["throw_expression"]            = UniversalNodeKind.Throw,
        ["function_call_expression"]    = UniversalNodeKind.Call,
        ["match_expression"]            = UniversalNodeKind.Match,
        ["arrow_function"]              = UniversalNodeKind.Lambda,
        ["named_label_statement"]       = UniversalNodeKind.Identifier,
        ["string"]                      = UniversalNodeKind.StringLiteral,
        ["integer"]                     = UniversalNodeKind.NumberLiteral,
        ["attribute"]                   = UniversalNodeKind.Attribute,
    });

    private static void RegisterOcaml() => Register("ocaml", new()
    {
        ["compilation_unit"]            = UniversalNodeKind.Module,
        ["value_definition"]            = UniversalNodeKind.Function,
        ["module_definition"]           = UniversalNodeKind.Namespace,
        ["type_definition"]             = UniversalNodeKind.Type,
        ["open_module"]                 = UniversalNodeKind.Import,
        ["let_binding"]                 = UniversalNodeKind.VariableDeclaration,
        ["application"]                 = UniversalNodeKind.Call,
        ["function"]                    = UniversalNodeKind.Lambda,
        ["match_expression"]            = UniversalNodeKind.Match,
        ["if_expression"]               = UniversalNodeKind.If,
        ["for_expression"]              = UniversalNodeKind.For,
        ["while_expression"]            = UniversalNodeKind.While,
        ["value_name"]                  = UniversalNodeKind.Identifier,
        ["string"]                      = UniversalNodeKind.StringLiteral,
        ["number"]                      = UniversalNodeKind.NumberLiteral,
    });

    private static void RegisterZig() => Register("zig", new()
    {
        ["root"]                        = UniversalNodeKind.Module,
        ["fn_proto"]                    = UniversalNodeKind.Function,
        ["fn_decl"]                     = UniversalNodeKind.Function,
        ["struct_decl"]                 = UniversalNodeKind.Struct,
        ["enum_decl"]                   = UniversalNodeKind.Enum,
        ["union_decl"]                  = UniversalNodeKind.Struct,
        ["import_expression"]           = UniversalNodeKind.Import,
        ["var_decl"]                    = UniversalNodeKind.VariableDeclaration,
        ["assign"]                      = UniversalNodeKind.Assignment,
        ["return_expr"]                 = UniversalNodeKind.Return,
        ["if_expr"]                     = UniversalNodeKind.If,
        ["while_expr"]                  = UniversalNodeKind.While,
        ["for_expr"]                    = UniversalNodeKind.For,
        ["switch_expr"]                 = UniversalNodeKind.Match,
        ["call"]                        = UniversalNodeKind.Call,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["string_literal"]              = UniversalNodeKind.StringLiteral,
        ["number_literal"]              = UniversalNodeKind.NumberLiteral,
    });

    private static void RegisterDart() => Register("dart", new()
    {
        ["program"]                     = UniversalNodeKind.Program,
        ["function_signature"]          = UniversalNodeKind.Function,
        ["class_definition"]            = UniversalNodeKind.Class,
        ["import_or_export"]            = UniversalNodeKind.Import,
        ["local_variable_declaration"]  = UniversalNodeKind.VariableDeclaration,
        ["assignment_expression"]       = UniversalNodeKind.Assignment,
        ["return_statement"]            = UniversalNodeKind.Return,
        ["if_statement"]                = UniversalNodeKind.If,
        ["while_statement"]             = UniversalNodeKind.While,
        ["for_statement"]               = UniversalNodeKind.For,
        ["switch_statement"]            = UniversalNodeKind.Match,
        ["function_expression_invocation"] = UniversalNodeKind.Call,
        ["function_expression"]         = UniversalNodeKind.Lambda,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["string_literal"]              = UniversalNodeKind.StringLiteral,
        ["decimal_integer_literal"]     = UniversalNodeKind.NumberLiteral,
    });

    private static void RegisterGroovy() => Register("groovy", new()
    {
        ["compilation_unit"]            = UniversalNodeKind.Module,
        ["method_declaration"]          = UniversalNodeKind.Method,
        ["class_declaration"]           = UniversalNodeKind.Class,
        ["import_statement"]            = UniversalNodeKind.Import,
        ["assignment_expression"]       = UniversalNodeKind.Assignment,
        ["return_statement"]            = UniversalNodeKind.Return,
        ["if_statement"]                = UniversalNodeKind.If,
        ["for_statement"]               = UniversalNodeKind.For,
        ["while_statement"]             = UniversalNodeKind.While,
        ["call_expression"]             = UniversalNodeKind.Call,
        ["closure"]                     = UniversalNodeKind.Closure,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["string_literal"]              = UniversalNodeKind.StringLiteral,
        ["number"]                      = UniversalNodeKind.NumberLiteral,
        ["annotation"]                  = UniversalNodeKind.Attribute,
    });

    private static void RegisterPerl() => Register("perl", new()
    {
        ["source_file"]                 = UniversalNodeKind.SourceFile,
        ["subroutine_definition"]       = UniversalNodeKind.Function,
        ["use_statement"]               = UniversalNodeKind.Import,
        ["assignment_statement"]        = UniversalNodeKind.Assignment,
        ["return_expression"]           = UniversalNodeKind.Return,
        ["if_statement"]                = UniversalNodeKind.If,
        ["unless_statement"]            = UniversalNodeKind.If,
        ["while_statement"]             = UniversalNodeKind.While,
        ["for_statement"]               = UniversalNodeKind.For,
        ["foreach_statement"]           = UniversalNodeKind.For,
        ["call_expression"]             = UniversalNodeKind.Call,
        ["scalar"]                      = UniversalNodeKind.Identifier,
        ["string_single_quoted"]        = UniversalNodeKind.StringLiteral,
        ["number"]                      = UniversalNodeKind.NumberLiteral,
    });

    private static void RegisterR() => Register("r", new()
    {
        ["program"]                     = UniversalNodeKind.Program,
        ["function_definition"]         = UniversalNodeKind.Function,
        ["left_assignment"]             = UniversalNodeKind.Assignment,
        ["right_assignment"]            = UniversalNodeKind.Assignment,
        ["if"]                          = UniversalNodeKind.If,
        ["while"]                       = UniversalNodeKind.While,
        ["for"]                         = UniversalNodeKind.For,
        ["call"]                        = UniversalNodeKind.Call,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["string"]                      = UniversalNodeKind.StringLiteral,
        ["integer"]                     = UniversalNodeKind.NumberLiteral,
        ["float"]                       = UniversalNodeKind.NumberLiteral,
    });

    private static void RegisterSql() => Register("sql", new()
    {
        ["program"]                     = UniversalNodeKind.Program,
        ["select_statement"]            = UniversalNodeKind.Call,
        ["insert_statement"]            = UniversalNodeKind.Assignment,
        ["update_statement"]            = UniversalNodeKind.Assignment,
        ["delete_statement"]            = UniversalNodeKind.Delete,
        ["create_statement"]            = UniversalNodeKind.Type,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["string"]                      = UniversalNodeKind.StringLiteral,
        ["number"]                      = UniversalNodeKind.NumberLiteral,
    });

    private static void RegisterHtml() => Register("html", new()
    {
        ["document"]                    = UniversalNodeKind.Module,
        ["element"]                     = UniversalNodeKind.Class,
        ["script_element"]              = UniversalNodeKind.Function,
        ["style_element"]               = UniversalNodeKind.Type,
        ["attribute"]                   = UniversalNodeKind.Attribute,
        ["text"]                        = UniversalNodeKind.StringLiteral,
    });

    private static void RegisterCss() => Register("css", new()
    {
        ["stylesheet"]                  = UniversalNodeKind.Module,
        ["rule_set"]                    = UniversalNodeKind.Class,
        ["at_rule"]                     = UniversalNodeKind.Attribute,
        ["declaration"]                 = UniversalNodeKind.Assignment,
        ["class_selector"]              = UniversalNodeKind.Identifier,
        ["id_selector"]                 = UniversalNodeKind.Identifier,
        ["string_value"]                = UniversalNodeKind.StringLiteral,
        ["integer_value"]               = UniversalNodeKind.NumberLiteral,
    });

    private static void RegisterJson() => Register("json", new()
    {
        ["document"]                    = UniversalNodeKind.Module,
        ["object"]                      = UniversalNodeKind.ObjectLiteral,
        ["array"]                       = UniversalNodeKind.ArrayLiteral,
        ["pair"]                        = UniversalNodeKind.Assignment,
        ["string"]                      = UniversalNodeKind.StringLiteral,
        ["number"]                      = UniversalNodeKind.NumberLiteral,
        ["true"]                        = UniversalNodeKind.BoolLiteral,
        ["false"]                       = UniversalNodeKind.BoolLiteral,
        ["null"]                        = UniversalNodeKind.NullLiteral,
    });

    private static void RegisterYaml() => Register("yaml", new()
    {
        ["stream"]                      = UniversalNodeKind.Module,
        ["block_mapping"]               = UniversalNodeKind.ObjectLiteral,
        ["block_sequence"]              = UniversalNodeKind.ArrayLiteral,
        ["block_mapping_pair"]          = UniversalNodeKind.Assignment,
        ["double_quote_scalar"]         = UniversalNodeKind.StringLiteral,
        ["single_quote_scalar"]         = UniversalNodeKind.StringLiteral,
        ["float_scalar"]                = UniversalNodeKind.NumberLiteral,
        ["integer_scalar"]              = UniversalNodeKind.NumberLiteral,
        ["boolean_scalar"]              = UniversalNodeKind.BoolLiteral,
        ["null_scalar"]                 = UniversalNodeKind.NullLiteral,
    });

    private static void RegisterToml() => Register("toml", new()
    {
        ["document"]                    = UniversalNodeKind.Module,
        ["table"]                       = UniversalNodeKind.Namespace,
        ["pair"]                        = UniversalNodeKind.Assignment,
        ["string"]                      = UniversalNodeKind.StringLiteral,
        ["integer"]                     = UniversalNodeKind.NumberLiteral,
        ["boolean"]                     = UniversalNodeKind.BoolLiteral,
        ["array"]                       = UniversalNodeKind.ArrayLiteral,
    });

    private static void RegisterMarkdown() => Register("markdown", new()
    {
        ["document"]                    = UniversalNodeKind.Module,
        ["atx_heading"]                 = UniversalNodeKind.Class,
        ["setext_heading"]              = UniversalNodeKind.Class,
        ["paragraph"]                   = UniversalNodeKind.StringLiteral,
        ["fenced_code_block"]           = UniversalNodeKind.Function,
        ["block_quote"]                 = UniversalNodeKind.With,
        ["list"]                        = UniversalNodeKind.ArrayLiteral,
        ["link"]                        = UniversalNodeKind.Identifier,
    });

    private static void RegisterProtobuf() => Register("protobuf", new()
    {
        ["source_file"]                 = UniversalNodeKind.SourceFile,
        ["message"]                     = UniversalNodeKind.Struct,
        ["service"]                     = UniversalNodeKind.Interface,
        ["rpc"]                         = UniversalNodeKind.Method,
        ["field"]                       = UniversalNodeKind.Field,
        ["enum"]                        = UniversalNodeKind.Enum,
        ["oneof"]                       = UniversalNodeKind.Match,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["string"]                      = UniversalNodeKind.StringLiteral,
        ["int_lit"]                     = UniversalNodeKind.NumberLiteral,
    });

    private static void RegisterSolidity() => Register("solidity", new()
    {
        ["source_unit"]                 = UniversalNodeKind.Module,
        ["contract_declaration"]        = UniversalNodeKind.Class,
        ["function_definition"]         = UniversalNodeKind.Function,
        ["modifier_definition"]         = UniversalNodeKind.Attribute,
        ["event_definition"]            = UniversalNodeKind.Type,
        ["state_variable_declaration"]  = UniversalNodeKind.Field,
        ["import_directive"]            = UniversalNodeKind.Import,
        ["expression_statement"]        = UniversalNodeKind.Call,
        ["if_statement"]                = UniversalNodeKind.If,
        ["for_statement"]               = UniversalNodeKind.For,
        ["while_statement"]             = UniversalNodeKind.While,
        ["return_statement"]            = UniversalNodeKind.Return,
        ["emit_statement"]              = UniversalNodeKind.Throw,
        ["identifier"]                  = UniversalNodeKind.Identifier,
        ["string_literal"]              = UniversalNodeKind.StringLiteral,
        ["number_literal"]              = UniversalNodeKind.NumberLiteral,
    });

    // ─── Registration Helper ──────────────────────────────────────────────────

    private static void Register(string langId, Dictionary<string, UniversalNodeKind> map)
        => _languageMaps[langId] = map;

    // ─── Normalization API ────────────────────────────────────────────────────

    /// <summary>
    /// Normalize a raw TreeSitterNode tree into a NormalizedAstNode tree.
    /// Unknown node types map to UniversalNodeKind.Unknown — never discarded.
    /// </summary>
    public static NormalizedAstNode Normalize(TreeSitterNode node, string languageId)
    {
        var map = _languageMaps.TryGetValue(languageId, out var m) ? m : null;
        return NormalizeNode(node, languageId, map);
    }

    private static NormalizedAstNode NormalizeNode(
        TreeSitterNode node,
        string langId,
        Dictionary<string, UniversalNodeKind>? map)
    {
        UniversalNodeKind kind = UniversalNodeKind.Unknown;
        if (map != null && map.TryGetValue(node.Type, out var found))
            kind = found;


        var children = node.Children
            .Select(c => NormalizeNode(c, langId, map))
            .ToList()
            .AsReadOnly();

        return new NormalizedAstNode(
            Kind: kind,
            NativeNodeType: node.Type,
            Language: langId,
            Name: node.Text.Split('\n')[0].Trim(),
            SourceText: node.Text,
            StartLine: node.StartLine,
            StartColumn: node.StartColumn,
            EndLine: node.EndLine,
            EndColumn: node.EndColumn,
            Children: children
        );
    }

    /// <summary>Returns whether a mapping exists for a language.</summary>
    public static bool HasMappingFor(string languageId)
        => _languageMaps.ContainsKey(languageId);

    /// <summary>Returns mapping coverage for a language (known node types count).</summary>
    public static int GetMappingCount(string languageId)
        => _languageMaps.TryGetValue(languageId, out var m) ? m.Count : 0;
}
