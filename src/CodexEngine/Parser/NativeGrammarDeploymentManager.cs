using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CodexEngine.Parser;

public class NativeGrammarDeploymentManager
{
    private static readonly Lazy<NativeGrammarDeploymentManager> _instance =
        new(() => new NativeGrammarDeploymentManager());
    public static NativeGrammarDeploymentManager Instance => _instance.Value;

    private static readonly Dictionary<string, string> AdversarialFixtures = new(StringComparer.OrdinalIgnoreCase)
    {
        ["go"] = @"package main
import ""fmt""
import ""math""
type User struct { Name string }
func process(u User) int {
    if u.Name == """" {
        for i := 0; i < 10; i++ {
            fmt.Println(i)
        }
        return -1
    }
    return x_unknown
}
func process(u User) string { return u.Name }
func main() {
    u := User{Name: ""Go""}
    fmt.Println(process(u))
}",
        ["java"] = @"import java.util.*;
public class User {
    private String name;
    public User(String name) { this.name = name; }
    public void process() {
        if (name == null) {
            for (int i = 0; i < 10; i++) {
                System.out.println(i);
            }
        } else {
            System.out.println(xUnknown);
        }
    }
    public void process() {}
}",
        ["cpp"] = @"#include <iostream>
#include <vector>
struct User { std::string name; };
int process(User u) {
    if (u.name == """") {
        for (int i = 0; i < 10; i++) {
            std::cout << i << std::endl;
        }
        return -1;
    }
    return x_unknown;
}
int process(User u) { return 0; }
int main() {
    User u;
    process(u);
}",
        ["c"] = @"#include <stdio.h>
struct User { char* name; };
int process(struct User u) {
    if (u.name == NULL) {
        for (int i = 0; i < 10; i++) {
            printf(""%d\n"", i);
        }
        return -1;
    }
    return x_unknown;
}
int process(struct User u) { return 0; }",
        ["php"] = @"<?php
use Foo\Bar;
class User {
    public $name;
    function process() {
        if (!$this->name) {
            for ($i = 0; $i < 10; $i++) {
                echo $i;
            }
        } else {
            echo $x_unknown;
        }
    }
    function process() {}
}",
        ["ruby"] = @"require 'json'
class User
  attr_accessor :name
  def process
    if @name.nil?
      10.times do |i|
        puts i
      end
    else
      puts x_unknown
    end
  end
  def process; end
end",
        ["swift"] = @"import Foundation
struct User {
    var name: String
    func process() {
        if name.isEmpty {
            for i in 0..<10 {
                print(i)
            }
        } else {
            print(x_unknown)
        }
    }
    func process() {}
}",
        ["kotlin"] = @"import java.io.*
class User(val name: String) {
    fun process() {
        if (name.isEmpty()) {
            for (i in 0 until 10) {
                println(i)
            }
        } else {
            println(xUnknown)
        }
    }
    fun process() {}
}",
        ["dart"] = @"import 'dart:math';
class User {
  String name;
  User(this.name);
  void process() {
    if (name.isEmpty) {
      for (int i = 0; i < 10; i++) {
        print(i);
      }
    } else {
      print(xUnknown);
    }
  }
  void process() {}
}",
        ["lua"] = @"local math = require(""math"")
function process(u)
    if u.name == nil then
        for i = 1, 10 do
            print(i)
        end
    else
        print(x_unknown)
    end
end
function process(u) return nil end"
    };

    public class GrammarManifestEntry
    {
        public string language { get; set; } = "";
        public string grammar { get; set; } = "";
        public string library { get; set; } = "";
        public string symbol { get; set; } = "";
        public List<string> extensions { get; set; } = new();
        public string runtimeStatus { get; set; } = "NOT_INSTALLED";
    }

    public class VerificationEvidence
    {
        public string language { get; set; } = "";
        public string libraryPath { get; set; } = "";
        public string sha256Hash { get; set; } = "";
        public string binaryArchitecture { get; set; } = "";
        public string processArchitecture { get; set; } = "";
        public string exportSymbol { get; set; } = "";
        public bool libraryLoaded { get; set; }
        public string? loadError { get; set; }
        public bool parserCreated { get; set; }
        public bool parseSucceeded { get; set; }
        public string? parseError { get; set; }
        public string rootNodeType { get; set; } = "null";
        public int childNodeCount { get; set; }
        public int maxAstDepth { get; set; }
        public string classification { get; set; } = "PARSER_ONLY_MANAGED_FALLBACK";
    }

    public static string GetAdversarialFixture(string languageId)
    {
        if (AdversarialFixtures.TryGetValue(languageId, out var snippet))
            return snippet;
        return $"// {languageId} fallback adversarial fixture\nvoid main() {{}}";
    }

    public void DeployAndVerifyAll()
    {
        // Find workspace root directory
        string workspaceRoot = AppContext.BaseDirectory;
        var di = new DirectoryInfo(workspaceRoot);
        while (di != null)
        {
            if (di.GetFiles("*.sln").Any() || di.GetDirectories(".git").Any())
            {
                workspaceRoot = di.FullName;
                break;
            }
            di = di.Parent!;
        }

        var registry = TreeSitterGrammarRegistry.Instance;
        var registered = registry.GetAllRegisteredGrammars();

        var manifestList = new List<GrammarManifestEntry>();
        var evidenceList = new List<VerificationEvidence>();

        string processArch = RuntimeInformation.ProcessArchitecture.ToString();

        foreach (var g in registered.OrderBy(x => x.LanguageId))
        {
            string langId = g.LanguageId;
            string grammarName = g.GrammarName;
            string libName = BuildLibraryName(grammarName);
            string symbolName = $"tree_sitter_{grammarName}";

            var entry = new GrammarManifestEntry
            {
                language = langId,
                grammar = grammarName,
                library = libName,
                symbol = symbolName,
                extensions = g.FileExtensions.ToList(),
                runtimeStatus = "NOT_INSTALLED"
            };

            // Discover grammar asset
            var discovery = NativeGrammarDiscovery.Instance.Discover(langId, grammarName);

            if (discovery.GrammarFound && !string.IsNullOrEmpty(discovery.GrammarPath))
            {
                string binaryPath = discovery.GrammarPath;
                string binArch = GetBinaryArchitecture(binaryPath);
                string sha256 = CalculateSHA256(binaryPath);

                // Run native P/Invoke pipeline checks
                var nativeResult = NativeTreeSitterRuntime.TryParseNative(
                    langId, grammarName, GetAdversarialFixture(langId));

                // Determine precise manifest status
                string status = "ASSET_FOUND";
                if (nativeResult.Status == NativeParseStatus.NATIVE_RUNTIME_UNAVAILABLE)
                    status = "LOAD_FAILED";
                else if (nativeResult.Status == NativeParseStatus.GRAMMAR_LOAD_FAILED)
                    status = "LOAD_FAILED";
                else if (nativeResult.Status == NativeParseStatus.LANGUAGE_SYMBOL_NOT_FOUND)
                    status = "SYMBOL_MISSING";
                else if (nativeResult.Status == NativeParseStatus.PARSER_CREATION_FAILED)
                    status = "PARSER_CREATION_FAILED";
                else if (nativeResult.Status == NativeParseStatus.NATIVE_PARSE_FAILED)
                    status = "PARSE_FAILED";
                else if (nativeResult.Status == NativeParseStatus.NATIVE_AST_VERIFIED)
                    status = "NATIVE_AST_VERIFIED";

                // Check architecture compatibility
                if (binArch != "Unknown" && !binArch.Equals(processArch, StringComparison.OrdinalIgnoreCase))
                {
                    status = "ABI_INCOMPATIBLE";
                }

                entry.runtimeStatus = status;

                evidenceList.Add(new VerificationEvidence
                {
                    language = langId,
                    libraryPath = binaryPath,
                    sha256Hash = sha256,
                    binaryArchitecture = binArch,
                    processArchitecture = processArch,
                    exportSymbol = symbolName,
                    libraryLoaded = nativeResult.GrammarDllLoaded,
                    loadError = nativeResult.GrammarDllError,
                    parserCreated = nativeResult.ParserCreated,
                    parseSucceeded = nativeResult.IsFullSuccess,
                    parseError = nativeResult.ParseExecutionError ?? nativeResult.ParserCreationError,
                    rootNodeType = nativeResult.RootNodeType,
                    childNodeCount = nativeResult.ChildNodeCount,
                    maxAstDepth = nativeResult.MaxAstDepth,
                    classification = nativeResult.IsFullSuccess ? "NATIVE_TREE_SITTER_AST" : "PARSER_ONLY_MANAGED_FALLBACK"
                });
            }
            else
            {
                entry.runtimeStatus = "NOT_INSTALLED";
            }

            manifestList.Add(entry);
        }

        // Write generated deployment manifests into reports/ (or baseDir fallback)
        string reportsDir = Path.Combine(workspaceRoot, "reports");
        try { Directory.CreateDirectory(reportsDir); } catch { reportsDir = workspaceRoot; }
        var opts = new JsonSerializerOptions { WriteIndented = true };

        // 1. GRAMMAR_RUNTIME_MANIFEST.json
        File.WriteAllText(Path.Combine(reportsDir, "GRAMMAR_RUNTIME_MANIFEST.json"),
            JsonSerializer.Serialize(manifestList, opts));

        // 2. NATIVE_AST_VERIFICATION_MATRIX.json
        File.WriteAllText(Path.Combine(reportsDir, "NATIVE_AST_VERIFICATION_MATRIX.json"),
            JsonSerializer.Serialize(evidenceList, opts));

        // 3. NATIVE_GRAMMAR_DEPLOYMENT_REPORT.json
        var reportObj = new
        {
            TotalRegistered = registered.Count,
            NotInstalled = manifestList.Count(e => e.runtimeStatus == "NOT_INSTALLED"),
            AssetFound = manifestList.Count(e => e.runtimeStatus == "ASSET_FOUND"),
            LoadFailed = manifestList.Count(e => e.runtimeStatus == "LOAD_FAILED"),
            SymbolMissing = manifestList.Count(e => e.runtimeStatus == "SYMBOL_MISSING"),
            AbiIncompatible = manifestList.Count(e => e.runtimeStatus == "ABI_INCOMPATIBLE"),
            ParserCreationFailed = manifestList.Count(e => e.runtimeStatus == "PARSER_CREATION_FAILED"),
            ParseFailed = manifestList.Count(e => e.runtimeStatus == "PARSE_FAILED"),
            NativeAstVerified = manifestList.Count(e => e.runtimeStatus == "NATIVE_AST_VERIFIED"),
            PlatformOS = RuntimeInformation.OSDescription,
            PlatformArch = processArch
        };
        File.WriteAllText(Path.Combine(reportsDir, "NATIVE_GRAMMAR_DEPLOYMENT_REPORT.json"),
            JsonSerializer.Serialize(reportObj, opts));

        // 4. NATIVE_GRAMMAR_DEPLOYMENT_REPORT.md
        var reportMd = new StringBuilder();
        reportMd.AppendLine("# Native Grammar Deployment & ABI Validation Report");
        reportMd.AppendLine($"**Generated**: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC | **OS**: {RuntimeInformation.OSDescription} | **Process Arch**: {processArch}");
        reportMd.AppendLine();
        reportMd.AppendLine("## Deployment Status Counts");
        reportMd.AppendLine("| Status | Count |");
        reportMd.AppendLine("| :--- | :--- |");
        reportMd.AppendLine($"| `NATIVE_AST_VERIFIED` | **{reportObj.NativeAstVerified}** |");
        reportMd.AppendLine($"| `ASSET_FOUND` (Unverified) | {reportObj.AssetFound} |");
        reportMd.AppendLine($"| `NOT_INSTALLED` | {reportObj.NotInstalled} |");
        reportMd.AppendLine($"| `LOAD_FAILED` | {reportObj.LoadFailed} |");
        reportMd.AppendLine($"| `SYMBOL_MISSING` | {reportObj.SymbolMissing} |");
        reportMd.AppendLine($"| `ABI_INCOMPATIBLE` | {reportObj.AbiIncompatible} |");
        reportMd.AppendLine($"| `PARSER_CREATION_FAILED` | {reportObj.ParserCreationFailed} |");
        reportMd.AppendLine($"| `PARSE_FAILED` | {reportObj.ParseFailed} |");
        reportMd.AppendLine();
        reportMd.AppendLine("## Active Grammar Evidence Matrix");
        reportMd.AppendLine("| Language | Path | SHA-256 | Arch | Symbol | Parser Created? | Parse Succeeded? | AST Root | Child Count | Max Depth |");
        reportMd.AppendLine("| :--- | :--- | :--- | :---: | :---: | :---: | :---: | :--- | :---: | :---: |");
        foreach (var ev in evidenceList)
        {
            reportMd.AppendLine($"| `{ev.language}` | `{Path.GetFileName(ev.libraryPath)}` | `{ev.sha256Hash.Substring(0, 10)}...` | {ev.binaryArchitecture} | `{ev.exportSymbol}` | {ev.parserCreated} | {ev.parseSucceeded} | `{ev.rootNodeType}` | {ev.childNodeCount} | {ev.maxAstDepth} |");
        }

        File.WriteAllText(Path.Combine(reportsDir, "NATIVE_GRAMMAR_DEPLOYMENT_REPORT.md"), reportMd.ToString());
    }

    private static string BuildLibraryName(string grammarName)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            return $"tree-sitter-{grammarName}.dll";
        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            return $"libtree-sitter-{grammarName}.dylib";
        return $"libtree-sitter-{grammarName}.so";
    }

    public static string GetBinaryArchitecture(string filePath)
    {
        try
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var br = new BinaryReader(fs);

            if (fs.Length < 64) return "Unknown";

            // Check PE (Windows)
            fs.Position = 0;
            ushort mz = br.ReadUInt16();
            if (mz == 0x5A4D) // 'MZ'
            {
                fs.Position = 0x3C;
                uint peOffset = br.ReadUInt32();
                if (fs.Length >= peOffset + 24)
                {
                    fs.Position = peOffset;
                    uint peSig = br.ReadUInt32();
                    if (peSig == 0x00004550) // 'PE\0\0'
                    {
                        ushort machine = br.ReadUInt16();
                        return machine switch
                        {
                            0x8664 => "X64",
                            0x014C => "X86",
                            0xAA64 => "Arm64",
                            _ => $"UnknownPE(0x{machine:X4})"
                        };
                    }
                }
            }

            // Check ELF (Linux)
            fs.Position = 0;
            if (fs.Length >= 20)
            {
                uint elfMagic = br.ReadUInt32();
                if (elfMagic == 0x464C457F) // '\x7fELF'
                {
                    fs.Position = 18;
                    ushort machine = br.ReadUInt16();
                    return machine switch
                    {
                        62 => "X64",
                        3 => "X86",
                        183 => "Arm64",
                        _ => $"UnknownELF({machine})"
                    };
                }
            }

            // Check Mach-O (macOS)
            fs.Position = 0;
            if (fs.Length >= 8)
            {
                uint magic = br.ReadUInt32();
                if (magic == 0xFEEDFACF || magic == 0xCFFAEDFE) // 64-bit
                {
                    fs.Position = 4;
                    uint cputype = br.ReadUInt32();
                    if (magic == 0xCFFAEDFE)
                        cputype = SwapEndianness(cputype);
                    return cputype switch
                    {
                        0x01000007 => "X64",
                        0x0100000C => "Arm64",
                        _ => $"UnknownMachO(0x{cputype:X8})"
                    };
                }
            }
        }
        catch { }
        return "Unknown";
    }

    private static uint SwapEndianness(uint value)
    {
        return ((value & 0x000000FF) << 24) |
               ((value & 0x0000FF00) << 8) |
               ((value & 0x00FF0000) >> 8) |
               ((value & 0xFF000000) >> 24);
    }

    private static string CalculateSHA256(string filePath)
    {
        try
        {
            using var sha = SHA256.Create();
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            byte[] hash = sha.ComputeHash(fs);
            var sb = new StringBuilder();
            foreach (byte b in hash)
                sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
        catch { return "unknown_hash"; }
    }
}
