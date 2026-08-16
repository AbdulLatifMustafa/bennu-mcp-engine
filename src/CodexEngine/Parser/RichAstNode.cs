using System;
using System.Collections.Generic;

namespace CodexEngine.Parser;

public enum RichAstNodeKind
{
    Module,
    FunctionDef,
    AsyncFunctionDef,
    ClassDef,
    InterfaceDef,
    StructDef,
    EnumDef,
    ImplBlock,
    TraitDef,
    Assignment,
    AugAssignment,
    VariableDecl,
    Call,
    IfStatement,
    ElifClause,
    ElseClause,
    WhileStatement,
    ForStatement,
    TryStatement,
    ExceptClause,
    ReturnStatement,
    ImportStatement,
    ExportStatement,
    Parameter,
    TypeAnnotation,
    Identifier,
    Literal,
    Block,
    Decorator,
    UnsafeBlock,
    Unknown
}

public record RichAstNode(
    RichAstNodeKind Kind,
    string Name,
    string RawText,
    int StartLine,
    int StartColumn,
    int EndLine,
    int EndColumn,
    IReadOnlyList<RichAstNode> Children,
    string? TypeAnnotation = null,
    string? NativeType = null,
    string? ExtraDetail = null
);
