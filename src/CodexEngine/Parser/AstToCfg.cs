using System;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Parser;

public record CfgBlock(
    int Id,
    string Label,
    int StartLine,
    int EndLine,
    List<string> Statements,
    List<int> Predecessors,
    List<int> Successors
);

public record CfgCallSite(
    int BlockId,
    string CalleeName,
    int Line,
    int Column
);

public record CfgGraph(
    List<CfgBlock> Blocks,
    List<CfgCallSite> CallSites,
    int EntryBlockId
);

public static class AstToCfg
{
    public static CfgGraph Build(TreeSitterNode root)
    {
        var blocks = new List<CfgBlock>();
        var callSites = new List<CfgCallSite>();
        int blockId = 0;
        var predecessors = new Stack<int>();

        var entry = new CfgBlock(blockId++, "entry", root.StartLine, root.EndLine, new(), new(), new());
        blocks.Add(entry);
        predecessors.Push(entry.Id);

        WalkCfg(root, blocks, callSites, ref blockId, predecessors, entry);

        return new CfgGraph(blocks, callSites, 0);
    }

    private static void WalkCfg(
        TreeSitterNode node,
        List<CfgBlock> blocks,
        List<CfgCallSite> callSites,
        ref int blockId,
        Stack<int> predecessors,
        CfgBlock current)
    {
        string type = node.Type;

        if (IsBranchType(type))
        {
            var branch = new CfgBlock(blockId++, "branch_" + type, node.StartLine, node.EndLine, new(), new(), new());
            branch.Predecessors.Add(current.Id);
            current.Successors.Add(branch.Id);
            blocks.Add(branch);
            predecessors.Push(branch.Id);
            foreach (var c in node.Children)
                WalkCfg(c, blocks, callSites, ref blockId, predecessors, branch);
            predecessors.Pop();
            return;
        }

        if (IsLoopType(type))
        {
            var loop = new CfgBlock(blockId++, "loop_" + type, node.StartLine, node.EndLine, new(), new(), new());
            loop.Predecessors.Add(current.Id);
            current.Successors.Add(loop.Id);
            loop.Successors.Add(loop.Id);
            blocks.Add(loop);
            predecessors.Push(loop.Id);
            foreach (var c in node.Children)
                WalkCfg(c, blocks, callSites, ref blockId, predecessors, loop);
            predecessors.Pop();
            return;
        }

        if (IsCallType(type))
        {
            string callee = ExtractCallee(node);
            if (!string.IsNullOrEmpty(callee))
            {
                callSites.Add(new CfgCallSite(current.Id, callee, node.StartLine, node.StartColumn));
            }
        }

        current.Statements.Add($"{type}:{node.Text?.Trim() ?? ""}");

        foreach (var child in node.Children)
        {
            WalkCfg(child, blocks, callSites, ref blockId, predecessors, current);
        }
    }

    private static bool IsBranchType(string type)
    {
        return type.Contains("if") || type.Contains("switch") || type.Contains("case") ||
               type.Contains("conditional") || type.Contains("ternary") ||
               type == "if_statement" || type == "switch_statement" || type == "case_statement" ||
               type == "if_expression" || type == "match_expression" || type == "match_arm";
    }

    private static bool IsLoopType(string type)
    {
        return type.Contains("while") || type.Contains("for") || type.Contains("each") ||
               type.Contains("loop") || type.Contains("until") ||
               type == "while_statement" || type == "for_statement" || type == "for_in_statement" ||
               type == "do_statement" || type == "repeat_statement";
    }

    private static bool IsCallType(string type)
    {
        return type.Contains("call") || type.Contains("invocation") || type.Contains("apply") ||
               type.Contains("send") || type.Contains("dispatch") ||
               type == "function_call" || type == "method_invocation";
    }

    private static string ExtractCallee(TreeSitterNode node)
    {
        return ExtractCalleeRecursive(node, 0);
    }

    private static string ExtractCalleeRecursive(TreeSitterNode node, int depth)
    {
        if (depth > 5) return "";

        string ct = node.Type;
        string ctText = node.Text?.Trim() ?? "";
        if ((ct == "identifier" || ct == "property_identifier" || ct == "name" ||
             ct == "method_name" || ct == "function_name" || ct == "directly_identified" ||
             ct == "member_access") &&
            !string.IsNullOrEmpty(ctText) && ctText.Length < 80 && !ctText.Contains('"'))
            return ctText;

        foreach (var c in node.Children)
        {
            string result = ExtractCalleeRecursive(c, depth + 1);
            if (!string.IsNullOrEmpty(result))
                return result;
        }
        return "";
    }
}
