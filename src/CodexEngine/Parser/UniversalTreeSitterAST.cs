using System;
using System.Collections.Generic;

namespace CodexEngine.Parser;

public class UniversalASTNode
{
    public string Language { get; set; } = string.Empty;
    public string GrammarName { get; set; } = string.Empty;
    public string NativeNodeId { get; set; } = string.Empty;
    public string NodeType { get; set; } = string.Empty;
    public string? ParentNodeId { get; set; }
    public IReadOnlyList<UniversalASTNode> Children { get; set; } = Array.Empty<UniversalASTNode>();
    public int StartByte { get; set; }
    public int EndByte { get; set; }
    public SourceSpan Location { get; set; } = new SourceSpan(1, 0, 1, 0);
    public bool IsNamedNode { get; set; } = true;
    public string? FieldName { get; set; }
    public string SourceText { get; set; } = string.Empty;
}

public class UniversalTreeSitterAST
{
    public string Language { get; }
    public string GrammarName { get; }
    public UniversalASTNode Root { get; }
    public int TotalNodes { get; }

    public UniversalTreeSitterAST(string language, string grammarName, UniversalASTNode root, int totalNodes)
    {
        Language = language;
        GrammarName = grammarName;
        Root = root ?? throw new ArgumentNullException(nameof(root));
        TotalNodes = totalNodes;
    }

    public static UniversalTreeSitterAST FromTreeSitterNode(string language, string grammarName, TreeSitterNode tsNode)
    {
        int totalCount = 0;

        UniversalASTNode ConvertNode(TreeSitterNode node, string? parentId)
        {
            totalCount++;
            string nodeId = $"node_{totalCount}_{node.Type}";
            var children = new List<UniversalASTNode>();

            foreach (var child in node.Children)
            {
                children.Add(ConvertNode(child, nodeId));
            }

            return new UniversalASTNode
            {
                Language = language,
                GrammarName = grammarName,
                NativeNodeId = nodeId,
                NodeType = node.Type,
                ParentNodeId = parentId,
                Children = children,
                StartByte = 0,
                EndByte = node.Text.Length,
                Location = new SourceSpan(node.StartLine, node.StartColumn, node.EndLine, node.EndColumn),
                IsNamedNode = true,
                FieldName = null,
                SourceText = node.Text
            };
        }

        var rootNode = ConvertNode(tsNode, null);
        return new UniversalTreeSitterAST(language, grammarName, rootNode, totalCount);
    }
}
