using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using CodexEngine.Persistence;
using Microsoft.Data.Sqlite;

namespace CodexEngine.Parser;

public record SymbolDefinition(
    string Name,
    string Kind,
    string FilePath,
    int Line,
    int Column,
    string Scope,
    string Language,
    string? TypeAnnotation
);

public static class ProjectSymbolIndex
{
    private static readonly List<SymbolDefinition> _symbols = new();
    private static readonly Dictionary<string, List<SymbolDefinition>> _symbolsByFile = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, List<SymbolDefinition>> _symbolsByName = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object _lock = new();

    public const int MaxSymbolsLimit = 50_000;

    public static void Ingest(SemanticEnrichment enrichment, string filePath, string language)
    {
        if (enrichment == null || string.IsNullOrWhiteSpace(filePath)) return;

        lock (_lock)
        {
            // O(1) file-scoped eviction from indices
            if (_symbolsByFile.TryGetValue(filePath, out var existingFileSymbols))
            {
                foreach (var sym in existingFileSymbols)
                {
                    _symbols.Remove(sym);
                    if (_symbolsByName.TryGetValue(sym.Name, out var nameList))
                    {
                        nameList.Remove(sym);
                        if (nameList.Count == 0) _symbolsByName.Remove(sym.Name);
                    }
                }
                _symbolsByFile.Remove(filePath);
            }

            // Monorepo protection: prevent unbounded symbol growth beyond MaxSymbolsLimit
            if (_symbols.Count >= MaxSymbolsLimit)
            {
                return;
            }

            var newFileSymbols = new List<SymbolDefinition>();
            foreach (var d in enrichment.Declarations)
            {
                if (_symbols.Count >= MaxSymbolsLimit) break;

                var sym = new SymbolDefinition(
                    d.Name, d.Kind, filePath, d.Line, d.Column, d.Scope, language, d.TypeAnnotation
                );
                _symbols.Add(sym);
                newFileSymbols.Add(sym);

                if (!_symbolsByName.TryGetValue(sym.Name, out var nameList))
                {
                    nameList = new List<SymbolDefinition>();
                    _symbolsByName[sym.Name] = nameList;
                }
                nameList.Add(sym);
            }
            _symbolsByFile[filePath] = newFileSymbols;
        }
    }

    public static SymbolDefinition? Resolve(string name, string language, string fromFile)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;

        lock (_lock)
        {
            if (!_symbolsByName.TryGetValue(name, out var candidates) || candidates.Count == 0)
                return null;

            return candidates
                .OrderByDescending(s =>
                {
                    double score = 0;
                    if (s.FilePath.Equals(fromFile, StringComparison.OrdinalIgnoreCase)) score += 10;
                    if (s.Language.Equals(language, StringComparison.OrdinalIgnoreCase)) score += 5;
                    if (s.Kind == "function" || s.Kind == "type") score += 2;
                    return score;
                })
                .FirstOrDefault();
        }
    }

    public static IReadOnlyList<SymbolDefinition> Search(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return Array.Empty<SymbolDefinition>();

        lock (_lock)
        {
            return _symbols
                .Where(s => s.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                .OrderBy(s => s.Name)
                .ToList();
        }
    }

    public static IReadOnlyList<SymbolDefinition> GetAllFromFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return Array.Empty<SymbolDefinition>();

        lock (_lock)
        {
            if (_symbolsByFile.TryGetValue(filePath, out var list))
            {
                return list.ToList();
            }
            return Array.Empty<SymbolDefinition>();
        }
    }

    public static int Count { get { lock (_lock) { return _symbols.Count; } } }

    public static void Clear()
    {
        lock (_lock)
        {
            _symbols.Clear();
            _symbolsByFile.Clear();
            _symbolsByName.Clear();
        }
    }

    public static void Save(Database db)
    {
        lock (_lock)
        {
            using var conn = db.CreateConnection();
            conn.Open();
            using var tx = conn.BeginTransaction();

            using var deleteCmd = conn.CreateCommand();
            deleteCmd.CommandText = "DELETE FROM symbol_index";
            deleteCmd.Transaction = tx;
            deleteCmd.ExecuteNonQuery();

            using var insertCmd = conn.CreateCommand();
            insertCmd.CommandText = @"
                INSERT INTO symbol_index (name, kind, file_path, line, col, scope, language, type_annotation)
                VALUES ($name, $kind, $file_path, $line, $col, $scope, $language, $type_annotation)";
            insertCmd.Transaction = tx;

            var pName = insertCmd.Parameters.Add("$name", SqliteType.Text);
            var pKind = insertCmd.Parameters.Add("$kind", SqliteType.Text);
            var pPath = insertCmd.Parameters.Add("$file_path", SqliteType.Text);
            var pLine = insertCmd.Parameters.Add("$line", SqliteType.Integer);
            var pCol = insertCmd.Parameters.Add("$col", SqliteType.Integer);
            var pScope = insertCmd.Parameters.Add("$scope", SqliteType.Text);
            var pLang = insertCmd.Parameters.Add("$language", SqliteType.Text);
            var pType = insertCmd.Parameters.Add("$type_annotation", SqliteType.Text);

            foreach (var s in _symbols)
            {
                pName.Value = s.Name;
                pKind.Value = s.Kind;
                pPath.Value = s.FilePath;
                pLine.Value = s.Line;
                pCol.Value = s.Column;
                pScope.Value = s.Scope;
                pLang.Value = s.Language;
                pType.Value = (object?)s.TypeAnnotation ?? DBNull.Value;
                insertCmd.ExecuteNonQuery();
            }

            tx.Commit();
        }
    }

    public static void Load(Database db)
    {
        lock (_lock)
        {
            Clear();
            using var conn = db.CreateConnection();
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT name, kind, file_path, line, col, scope, language, type_annotation FROM symbol_index";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var sym = new SymbolDefinition(
                    reader.GetString(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetInt32(3),
                    reader.GetInt32(4),
                    reader.GetString(5),
                    reader.GetString(6),
                    reader.IsDBNull(7) ? null : reader.GetString(7)
                );
                _symbols.Add(sym);

                if (!_symbolsByFile.TryGetValue(sym.FilePath, out var fileList))
                {
                    fileList = new List<SymbolDefinition>();
                    _symbolsByFile[sym.FilePath] = fileList;
                }
                fileList.Add(sym);

                if (!_symbolsByName.TryGetValue(sym.Name, out var nameList))
                {
                    nameList = new List<SymbolDefinition>();
                    _symbolsByName[sym.Name] = nameList;
                }
                nameList.Add(sym);
            }
        }
    }
}
