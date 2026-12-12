using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace CodexEngine.Parser;

// ══════════════════════════════════════════════════════════════════════════════
//  EXPERT SECURITY RULE ENGINE — 25+ LANGUAGES
//  Every analyzer is written as an expert engineer who deeply understands each
//  language's unique attack surface, idioms, and vulnerability patterns.
//  Design rationale: Language-specific pattern intelligence goes far beyond
//  generic regex — each rule carries severity, CWE mapping, and fix guidance.
// ══════════════════════════════════════════════════════════════════════════════

// ─── Shared rule helper ───────────────────────────────────────────────────────

file static class Rule
{
    private static readonly Regex SecretAssignRegex = new(
        @"(?i)\b(api[_-]?key|api[_-]?token|secret[_-]?key|secret|password|passwd|access[_-]?token|auth[_-]?token|client[_-]?secret|bearer|token)\b\s*[:=]\s*['""`]([^'""`\r\n]{8,})['""`]",
        RegexOptions.Compiled);

    private static readonly Regex KnownTokenPrefixRegex = new(
        @"\b(?:gh[pousr]_[A-Za-z0-9_]{12,}|github_pat_[A-Za-z0-9_]{20,}|sk-[A-Za-z0-9\-_]{16,}|AKIA[0-9A-Z]{16}|AIza[0-9A-Za-z\-_]{30,}|xox[bp]-[A-Za-z0-9\-]{12,})\b",
        RegexOptions.Compiled);

    /// <summary>
    /// Create a SecurityFinding from a regex match on a single code line.
    /// Captures line number, severity, CWE and fix automatically.
    /// </summary>
    public static SecurityFinding Make(
        string ruleId,
        string message,
        int lineNum,
        int lineLen,
        string severity,
        string language,
        string filePath,
        double confidence = 0.90)
        => new(ruleId, message, lineNum, severity, language, filePath,
               new SourceSpan(lineNum, 0, lineNum, lineLen),
               AnalysisReality.Heuristic, confidence);

    /// <summary>Computes Shannon entropy (bits per character) for credential string scoring.</summary>
    public static double ShannonEntropy(string value)
    {
        if (string.IsNullOrEmpty(value)) return 0.0;
        var counts = new Dictionary<char, int>();
        foreach (char c in value)
            counts[c] = counts.TryGetValue(c, out int n) ? n + 1 : 1;

        double entropy = 0.0;
        double len = value.Length;
        foreach (int count in counts.Values)
        {
            double p = count / len;
            entropy -= p * Math.Log2(p);
        }
        return entropy;
    }

    /// <summary>Detects hardcoded secret assignments or high-confidence provider token prefixes on a line.</summary>
    public static bool HasHardcodedCredential(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return false;
        if (KnownTokenPrefixRegex.IsMatch(line)) return true;

        var m = SecretAssignRegex.Match(line);
        if (!m.Success) return false;

        string literal = m.Groups[2].Value;
        if (literal.Contains("REPLACE", StringComparison.OrdinalIgnoreCase) ||
            literal.Contains("YOUR_", StringComparison.OrdinalIgnoreCase) ||
            literal == "********")
            return false;

        return ShannonEntropy(literal) >= 2.4 || literal.Length >= 10;
    }

    /// <summary>Detects dynamic SQL assembly using string concatenation, interpolation, or format operators.</summary>
    public static bool HasDynamicSqlBuild(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return false;
        return Regex.IsMatch(line, @"(?i)(?:SELECT\s+.+\s+FROM|INSERT\s+INTO|UPDATE\s+.+\s+SET|DELETE\s+FROM)\b.*(?:['""]\s*\+|\+\s*[a-zA-Z_]|%s|\.format\s*\()")
            || Regex.IsMatch(line, @"(?i)f['""][^'""]*(?:SELECT\s+.+\s+FROM|INSERT\s+INTO|UPDATE\s+.+\s+SET|DELETE\s+FROM)\b");
    }
}

// ══════════════════════════════════════════════════════════════════════════════
//  JAVA  — Expert Security Analyzer
//  Attack surface: SQL injection, XXE, SSRF, Java deserialization,
//  Path traversal, Hardcoded secrets, Command injection, XXS via JSP
// ══════════════════════════════════════════════════════════════════════════════
public class JavaSecurityAnalyzer : SecurityAnalyzer
{
    public override string Language => "java";

    public override IReadOnlyList<SecurityFinding> Analyze(string filePath, string codeContent)
    {
        var findings = new List<SecurityFinding>();
        var lines    = codeContent.Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string raw    = lines[i];
            string line   = raw.Trim();
            int    ln     = i + 1;
            int    len    = raw.Length;

            // SQL injection — string concatenation into executeQuery/executeUpdate/execute
            if (Regex.IsMatch(line, @"(?i)(executeQuery|executeUpdate|execute|prepareStatement)\s*\(\s*""") &&
                (line.Contains("\" +") || line.Contains("+ \"")))
                findings.Add(Rule.Make("SEC002_SQL_INJECTION",
                    "CWE-89: SQL query built via string concatenation — use PreparedStatement with parameterized queries.",
                    ln, len, "Critical", "java", filePath, 0.95));

            // Raw Statement.execute (non-prepared) with variables (any execute/executeQuery/executeUpdate with an argument)
            if (Regex.IsMatch(line, @"(?i)\b(execute|executeQuery|executeUpdate)\s*\(\s*[^)\s]") &&
                !line.Contains("Prepared"))
                findings.Add(Rule.Make("SEC002_SQL_INJECTION_RAW_STATEMENT",
                    "CWE-89: Raw Statement used — switch to PreparedStatement to prevent SQL injection.",
                    ln, len, "High", "java", filePath, 0.90));

            // Java deserialization — ObjectInputStream
            if (Regex.IsMatch(line, @"(?i)ObjectInputStream|readObject\s*\("))
                findings.Add(Rule.Make("SEC006_INSECURE_DESERIALIZATION",
                    "CWE-502: Java deserialization of untrusted data via ObjectInputStream — use safe deserialization library.",
                    ln, len, "Critical", "java", filePath, 0.92));

            // Command injection — Runtime.exec / ProcessBuilder with user input
            if (Regex.IsMatch(line, @"(?i)(Runtime\.getRuntime\(\)\s*\.exec|new\s+ProcessBuilder)\s*\("))
                findings.Add(Rule.Make("SEC007_COMMAND_INJECTION",
                    "CWE-78: OS command execution detected — validate and sanitize all inputs before passing to exec().",
                    ln, len, "Critical", "java", filePath, 0.88));

            // XXE — XML parsing without disabling external entities
            if (Regex.IsMatch(line, @"(?i)(DocumentBuilderFactory|SAXParserFactory|XMLInputFactory)\s*\.\s*newInstance"))
                findings.Add(Rule.Make("SEC008_XXE_RISK",
                    "CWE-611: XML parser instantiation — ensure external entity processing is disabled to prevent XXE.",
                    ln, len, "High", "java", filePath, 0.85));

            // Hardcoded secrets
            if (Regex.IsMatch(line, @"(?i)(password|secret|api_?key|token|credentials)\s*=\s*""[^""]{6,}"""))
                findings.Add(Rule.Make("SEC001_HARDCODED_SECRET",
                    "CWE-798: Hardcoded credential or secret detected — use environment variables or a secrets manager.",
                    ln, len, "High", "java", filePath, 0.88));

            // Path traversal
            if (Regex.IsMatch(line, @"(?i)new\s+File\s*\(\s*.*\+") || Regex.IsMatch(line, @"(?i)Paths\.get\s*\(.*\+"))
                findings.Add(Rule.Make("SEC009_PATH_TRAVERSAL",
                    "CWE-22: File path built via concatenation — validate with canonical path check to prevent traversal.",
                    ln, len, "High", "java", filePath, 0.80));

            // Weak crypto
            if (Regex.IsMatch(line, @"(?i)getInstance\s*\(\s*""(MD5|SHA-1|DES|RC4|ECB)"""))
                findings.Add(Rule.Make("SEC003_WEAK_CRYPTO",
                    "CWE-327: Weak or broken cryptographic algorithm detected — use SHA-256/AES-GCM minimum.",
                    ln, len, "High", "java", filePath, 0.95));

            // SSRF — URL connection with user-controlled input
            if (Regex.IsMatch(line, @"(?i)new\s+URL\s*\(.*\+") && Regex.IsMatch(line, @"(?i)openConnection|openStream"))
                findings.Add(Rule.Make("SEC010_SSRF",
                    "CWE-918: Outbound URL constructed from dynamic input — validate against allowlist to prevent SSRF.",
                    ln, len, "High", "java", filePath, 0.82));
        }

        return findings;
    }
}

// ══════════════════════════════════════════════════════════════════════════════
//  PHP  — Expert Security Analyzer
//  Attack surface: SQL injection, XSS, RCE via eval, LFI/RFI, CSRF,
//  Unserialize, Command injection, Hardcoded secrets
// ══════════════════════════════════════════════════════════════════════════════
public class PhpSecurityAnalyzer : SecurityAnalyzer
{
    public override string Language => "php";

    public override IReadOnlyList<SecurityFinding> Analyze(string filePath, string codeContent)
    {
        var findings = new List<SecurityFinding>();
        var lines    = codeContent.Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string raw  = lines[i];
            string line = raw.Trim();
            int    ln   = i + 1;
            int    len  = raw.Length;

            // SQL injection — string interpolation / concatenation in query
            if (Regex.IsMatch(line, @"(?i)(mysql_query|mysqli_query|query|prepare)\s*\(") &&
                (Regex.IsMatch(line, @"\$_(GET|POST|REQUEST|COOKIE)") ||
                 Regex.IsMatch(line, @""".*\$[a-zA-Z_]""|'.*\$[a-zA-Z_]|"".*\.\s*\$")))
                findings.Add(Rule.Make("SEC002_SQL_INJECTION",
                    "CWE-89: SQL query uses unsanitized user input — use PDO prepared statements with parameter binding.",
                    ln, len, "Critical", "php", filePath, 0.95));

            // Direct variable interpolation in SQL string
            if (Regex.IsMatch(line, @"(?i)(SELECT|INSERT|UPDATE|DELETE|WHERE).*\$[a-zA-Z_]\w*"))
                findings.Add(Rule.Make("SEC002_SQL_INJECTION_INTERPOLATION",
                    "CWE-89: Direct user input interpolated into SQL — sanitize with PDO or mysqli prepared statements.",
                    ln, len, "Critical", "php", filePath, 0.97));

            // XSS — echoing user input without htmlspecialchars
            if (Regex.IsMatch(line, @"(?i)(echo|print)\s+\$_(GET|POST|REQUEST|COOKIE)") ||
                (Regex.IsMatch(line, @"(?i)(echo|print)") &&
                 Regex.IsMatch(line, @"\$_(GET|POST|REQUEST|COOKIE)") &&
                 !line.Contains("htmlspecialchars") && !line.Contains("htmlentities")))
                findings.Add(Rule.Make("SEC011_XSS",
                    "CWE-79: Unescaped user input echoed to output — wrap with htmlspecialchars(ENT_QUOTES, 'UTF-8').",
                    ln, len, "High", "php", filePath, 0.93));

            // RCE — eval with user input
            if (Regex.IsMatch(line, @"(?i)eval\s*\(") && Regex.IsMatch(line, @"\$_(GET|POST|REQUEST|COOKIE)"))
                findings.Add(Rule.Make("SEC004_INSECURE_EVAL",
                    "CWE-95: eval() with user-controlled input enables Remote Code Execution.",
                    ln, len, "Critical", "php", filePath, 0.98));

            // eval() even without explicit user input — dangerous pattern
            if (Regex.IsMatch(line, @"(?i)\beval\s*\("))
                findings.Add(Rule.Make("SEC004_EVAL_USAGE",
                    "CWE-95: eval() usage detected — avoid eval entirely; use structured dispatch instead.",
                    ln, len, "High", "php", filePath, 0.85));

            // Command injection — system/exec/passthru/shell_exec with user input
            if (Regex.IsMatch(line, @"(?i)(system|exec|passthru|shell_exec|popen|proc_open)\s*\("))
                findings.Add(Rule.Make("SEC007_COMMAND_INJECTION",
                    "CWE-78: Shell command execution — use escapeshellcmd()/escapeshellarg() and validate all inputs.",
                    ln, len, "Critical", "php", filePath, 0.90));

            // LFI/RFI — include/require with dynamic variable
            if (Regex.IsMatch(line, @"(?i)(include|require|include_once|require_once)\s*[\(\s]\s*\$[a-zA-Z_]\w*"))
                findings.Add(Rule.Make("SEC012_LFI_RFI",
                    "CWE-98: File inclusion with dynamic path allows Local/Remote File Inclusion.",
                    ln, len, "Critical", "php", filePath, 0.97));

            // PHP unserialize
            if (Regex.IsMatch(line, @"(?i)\bunserialize\s*\("))
                findings.Add(Rule.Make("SEC006_INSECURE_DESERIALIZATION",
                    "CWE-502: PHP unserialize() on untrusted data — use JSON decode or implement __wakeup guards.",
                    ln, len, "Critical", "php", filePath, 0.92));

            // Hardcoded credentials
            if (Regex.IsMatch(line, @"(?i)(password|secret|api_?key|db_pass)\s*=\s*['""][^'""]{6,}['""]"))
                findings.Add(Rule.Make("SEC001_HARDCODED_SECRET",
                    "CWE-798: Hardcoded credential — store in environment variables or a secrets manager.",
                    ln, len, "High", "php", filePath, 0.88));

            // CSRF — form processing without token validation
            if (Regex.IsMatch(line, @"(?i)\$_(POST|REQUEST)\[['""]") &&
                !Regex.IsMatch(string.Join("\n", lines), @"(?i)(csrf|_token|nonce|verify)"))
                findings.Add(Rule.Make("SEC013_CSRF_RISK",
                    "CWE-352: POST form processing detected without apparent CSRF token validation.",
                    ln, len, "Medium", "php", filePath, 0.70));
        }

        return findings;
    }
}

// ══════════════════════════════════════════════════════════════════════════════
//  RUBY  — Expert Security Analyzer
//  Attack surface: Command injection, Mass assignment, SSRF, SQL injection,
//  Eval/erb injection, Deserialization (Marshal), XSS, Open redirect
// ══════════════════════════════════════════════════════════════════════════════
public class RubySecurityAnalyzer : SecurityAnalyzer
{
    public override string Language => "ruby";

    public override IReadOnlyList<SecurityFinding> Analyze(string filePath, string codeContent)
    {
        var findings = new List<SecurityFinding>();
        var lines    = codeContent.Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string raw  = lines[i];
            string line = raw.Trim();
            int    ln   = i + 1;
            int    len  = raw.Length;

            // eval() injection
            if (Regex.IsMatch(line, @"(?i)\beval\s*[\(\s]"))
                findings.Add(Rule.Make("SEC004_INSECURE_EVAL",
                    "CWE-95: Ruby eval() detected — arbitrary code execution risk; use safe dispatch patterns instead.",
                    ln, len, "Critical", "ruby", filePath, 0.95));

            // Backtick command execution
            if (Regex.IsMatch(line, @"`[^`]*`"))
                findings.Add(Rule.Make("SEC007_COMMAND_INJECTION",
                    "CWE-78: Backtick shell execution in Ruby — use Open3.capture or shellwords to sanitize arguments.",
                    ln, len, "Critical", "ruby", filePath, 0.90));

            // system() / exec() / %x()
            if (Regex.IsMatch(line, @"(?i)\b(system|exec|spawn|IO\.popen|Open3)\s*[\(\s%]") ||
                Regex.IsMatch(line, @"%x\{"))
                findings.Add(Rule.Make("SEC007_COMMAND_INJECTION_SYSTEM",
                    "CWE-78: Shell execution via system/exec — validate and escape all user-derived arguments.",
                    ln, len, "Critical", "ruby", filePath, 0.90));

            // SQL injection — raw string in where/find_by_sql
            if (Regex.IsMatch(line, @"(?i)(where|find_by_sql|execute|select)\s*\(\s*"".*#\{") ||
                Regex.IsMatch(line, @"(?i)(where|find_by_sql)\s*\(\s*"".*\+"))
                findings.Add(Rule.Make("SEC002_SQL_INJECTION",
                    "CWE-89: ActiveRecord query uses string interpolation — use parameterized .where('col = ?', val) syntax.",
                    ln, len, "Critical", "ruby", filePath, 0.93));

            // Marshal deserialization
            if (Regex.IsMatch(line, @"(?i)\bMarshal\.load\b"))
                findings.Add(Rule.Make("SEC006_INSECURE_DESERIALIZATION",
                    "CWE-502: Marshal.load on untrusted data enables arbitrary code execution — use JSON.parse instead.",
                    ln, len, "Critical", "ruby", filePath, 0.97));

            // YAML.load (can deserialize objects in Ruby < 4.0)
            if (Regex.IsMatch(line, @"(?i)\bYAML\.load\b") && !line.Contains("safe_load"))
                findings.Add(Rule.Make("SEC006_YAML_DESERIALIZATION",
                    "CWE-502: YAML.load can deserialize Ruby objects — use YAML.safe_load to restrict to primitives.",
                    ln, len, "High", "ruby", filePath, 0.92));

            // XSS in Rails — html_safe / raw without sanitize
            if (Regex.IsMatch(line, @"(?i)(\.html_safe|raw\s*\()") && !line.Contains("sanitize"))
                findings.Add(Rule.Make("SEC011_XSS",
                    "CWE-79: html_safe/raw bypasses Rails XSS escaping — pass user content through sanitize() first.",
                    ln, len, "High", "ruby", filePath, 0.88));

            // Mass assignment — permit(:all) or no strong params
            if (Regex.IsMatch(line, @"(?i)params\.permit!\s*\(|\.permit\s*\(\s*:all"))
                findings.Add(Rule.Make("SEC014_MASS_ASSIGNMENT",
                    "CWE-915: Mass assignment with :all permits any attribute — enumerate only allowed params explicitly.",
                    ln, len, "High", "ruby", filePath, 0.90));

            // Hardcoded secret/key
            if (Regex.IsMatch(line, @"(?i)(secret|password|api_key|token)\s*=\s*['""][^'""]{6,}['""]"))
                findings.Add(Rule.Make("SEC001_HARDCODED_SECRET",
                    "CWE-798: Hardcoded secret — use Rails credentials or ENV variables.",
                    ln, len, "High", "ruby", filePath, 0.87));

            // Open redirect
            if (Regex.IsMatch(line, @"(?i)redirect_to\s+params\[") ||
                Regex.IsMatch(line, @"(?i)redirect_to\s+.*params\."))
                findings.Add(Rule.Make("SEC015_OPEN_REDIRECT",
                    "CWE-601: Redirect to user-controlled URL — validate destination against an allowlist.",
                    ln, len, "Medium", "ruby", filePath, 0.82));
        }

        return findings;
    }
}

// ══════════════════════════════════════════════════════════════════════════════
//  PYTHON (ENHANCED) — Expert Security Analyzer
//  Extended: pickle deserialization, subprocess injection, SQL injection,
//  SSTI, XML XXE, Cryptography weaknesses, Path traversal
// ══════════════════════════════════════════════════════════════════════════════
public class PythonExpertSecurityAnalyzer : SecurityAnalyzer
{
    public override string Language => "python";

    public override IReadOnlyList<SecurityFinding> Analyze(string filePath, string codeContent)
    {
        var findings = new List<SecurityFinding>();
        var lines    = codeContent.Split('\n');
        var dynamicSqlVars = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < lines.Length; i++)
        {
            string raw  = lines[i];
            string line = raw.Trim();
            int    ln   = i + 1;
            int    len  = raw.Length;

            // Hardcoded secret (variable name match + Shannon entropy / token prefix)
            if (Rule.HasHardcodedCredential(line))
                findings.Add(Rule.Make("SEC001_HARDCODED_SECRET",
                    "CWE-798: Hardcoded secret or API token — use os.environ or a secrets manager.", ln, len, "High", "python", filePath, 0.92));

            // SQL injection — track dynamically constructed SQL variables and direct execute calls
            var sqlVarAssign = Regex.Match(line, @"^([a-zA-Z_][a-zA-Z0-9_]*)\s*=\s*(.+)$");
            if (sqlVarAssign.Success && Rule.HasDynamicSqlBuild(sqlVarAssign.Groups[2].Value))
            {
                dynamicSqlVars.Add(sqlVarAssign.Groups[1].Value);
                findings.Add(Rule.Make("SEC002_SQL_INJECTION",
                    $"CWE-89: Dynamic SQL query constructed via concatenation/formatting into '{sqlVarAssign.Groups[1].Value}' — use parameterized placeholders.",
                    ln, len, "High", "python", filePath, 0.91));
            }
            else if (Regex.IsMatch(line, @"(?i)(execute|executemany|query)\s*\(") &&
                     (Rule.HasDynamicSqlBuild(line) || dynamicSqlVars.Any(v => Regex.IsMatch(line, @"\b" + Regex.Escape(v) + @"\b"))))
            {
                findings.Add(Rule.Make("SEC002_SQL_INJECTION",
                    "CWE-89: SQL execution receives dynamically constructed query — pass parameterized tuple/dict arguments instead.",
                    ln, len, "Critical", "python", filePath, 0.94));
            }

            // eval / exec
            if (Regex.IsMatch(line, @"\b(eval|exec)\s*\("))
                findings.Add(Rule.Make("SEC004_INSECURE_EVAL",
                    "CWE-95: eval/exec with dynamic input enables RCE — use ast.literal_eval for data or rewrite as explicit dispatch.",
                    ln, len, "Critical", "python", filePath, 0.95));

            // pickle / shelve deserialization
            if (Regex.IsMatch(line, @"(?i)\bpickle\.(loads?|load)\s*\(") ||
                Regex.IsMatch(line, @"(?i)\bshelve\.open\s*\(") ||
                Regex.IsMatch(line, @"(?i)\bjoblib\.load\s*\("))
                findings.Add(Rule.Make("SEC006_INSECURE_DESERIALIZATION",
                    "CWE-502: pickle/shelve/joblib deserializes arbitrary Python objects — use JSON or MessagePack for untrusted data.",
                    ln, len, "Critical", "python", filePath, 0.97));

            // subprocess with shell=True
            if (Regex.IsMatch(line, @"(?i)(subprocess\.(call|run|Popen|check_output)|os\.system)\s*\(") &&
                line.Contains("shell=True"))
                findings.Add(Rule.Make("SEC007_COMMAND_INJECTION",
                    "CWE-78: subprocess with shell=True + user input = command injection — pass args as list with shell=False.",
                    ln, len, "Critical", "python", filePath, 0.95));

            // os.system / os.popen
            if (Regex.IsMatch(line, @"(?i)\bos\.(system|popen)\s*\("))
                findings.Add(Rule.Make("SEC007_OS_INJECTION",
                    "CWE-78: os.system/popen passes string to shell — use subprocess list syntax with shell=False.",
                    ln, len, "Critical", "python", filePath, 0.90));

            // XML XXE — ElementTree / lxml / minidom without defused
            if (Regex.IsMatch(line, @"(?i)(ET\.parse|etree\.parse|minidom\.parseString|lxml\.etree\.parse)\s*\(") &&
                !codeContent.Contains("defusedxml"))
                findings.Add(Rule.Make("SEC008_XXE",
                    "CWE-611: XML parsed without XXE protection — use defusedxml library to prevent XXE attacks.",
                    ln, len, "High", "python", filePath, 0.88));

            // SSTI — Jinja2 Template(user_input)
            if (Regex.IsMatch(line, @"(?i)(Template|from_string)\s*\(\s*\w*input\w*") ||
                Regex.IsMatch(line, @"(?i)jinja2\.Template\s*\("))
                findings.Add(Rule.Make("SEC016_SSTI",
                    "CWE-1336: Server-Side Template Injection — never pass user input as a template string; use render_template_string with data only.",
                    ln, len, "Critical", "python", filePath, 0.90));

            // Weak hash — MD5 / SHA1
            if (Regex.IsMatch(line, @"(?i)hashlib\.(md5|sha1)\s*\("))
                findings.Add(Rule.Make("SEC003_WEAK_CRYPTO",
                    "CWE-327: MD5/SHA1 is cryptographically broken — use hashlib.sha256 or bcrypt for passwords.",
                    ln, len, "High", "python", filePath, 0.92));

            // Path traversal
            if (Regex.IsMatch(line, @"(?i)(open|os\.path\.join)\s*\(.*request\.(args|form|values|data)") ||
                Regex.IsMatch(line, @"(?i)(open|os\.path\.join)\s*\(.*input\s*\("))
                findings.Add(Rule.Make("SEC009_PATH_TRAVERSAL",
                    "CWE-22: File path derived from user input — validate with os.path.realpath and restrict to allowed base.",
                    ln, len, "High", "python", filePath, 0.85));

            // assert used for security (disabled with -O)
            if (Regex.IsMatch(line, @"(?i)\bassert\b.*\b(authenticated|admin|permission|role)\b"))
                findings.Add(Rule.Make("SEC017_ASSERT_SECURITY",
                    "CWE-617: assert used for access control — assertions are removed with -O flag; use explicit checks.",
                    ln, len, "Medium", "python", filePath, 0.87));
        }

        return findings;
    }
}

// ══════════════════════════════════════════════════════════════════════════════
//  JAVASCRIPT / TYPESCRIPT (ENHANCED) — Expert Security Analyzer
// ══════════════════════════════════════════════════════════════════════════════
public class JavaScriptExpertSecurityAnalyzer : SecurityAnalyzer
{
    public override string Language => "javascript";

    public override IReadOnlyList<SecurityFinding> Analyze(string filePath, string codeContent)
    {
        var findings = new List<SecurityFinding>();
        var lines    = codeContent.Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string raw  = lines[i];
            string line = raw.Trim();
            int    ln   = i + 1;
            int    len  = raw.Length;

            // eval() — generic
            if (Regex.IsMatch(line, @"\beval\s*\("))
                findings.Add(Rule.Make("SEC004_INSECURE_EVAL",
                    "CWE-95: eval() executes arbitrary code — use JSON.parse or structured dispatch.", ln, len, "Critical", "javascript", filePath, 0.97));

            // new Function() — equivalent to eval
            if (Regex.IsMatch(line, @"\bnew\s+Function\s*\("))
                findings.Add(Rule.Make("SEC004_NEW_FUNCTION",
                    "CWE-95: new Function() is equivalent to eval() — avoid or use a safe expression parser.", ln, len, "Critical", "javascript", filePath, 0.95));

            // innerHTML / outerHTML assignment — XSS
            if (Regex.IsMatch(line, @"\.innerHTML\s*=|\.outerHTML\s*="))
                findings.Add(Rule.Make("SEC011_XSS_INNERHTML",
                    "CWE-79: innerHTML/outerHTML assignment with dynamic data — use textContent or DOMPurify.sanitize().", ln, len, "High", "javascript", filePath, 0.90));

            // document.write
            if (Regex.IsMatch(line, @"document\.write\s*\("))
                findings.Add(Rule.Make("SEC011_XSS_DOCUMENT_WRITE",
                    "CWE-79: document.write() with user data enables XSS — use safe DOM APIs instead.", ln, len, "High", "javascript", filePath, 0.88));

            // SQL injection in node-mysql / pg / knex raw
            if (Regex.IsMatch(line, @"(?i)(query|raw|knex\.raw)\s*\(\s*[`'""].*\$\{|[`'""].*\+\s*\w"))
                findings.Add(Rule.Make("SEC002_SQL_INJECTION",
                    "CWE-89: SQL built with template literal or concatenation — use parameterized queries (? / $1 placeholders).", ln, len, "Critical", "javascript", filePath, 0.93));

            // Prototype pollution
            if (Regex.IsMatch(line, @"__proto__|constructor\.prototype"))
                findings.Add(Rule.Make("SEC018_PROTOTYPE_POLLUTION",
                    "CWE-1321: Prototype pollution risk — validate keys against Object.keys before merging user-supplied objects.", ln, len, "High", "javascript", filePath, 0.85));

            // Path traversal in Node
            if (Regex.IsMatch(line, @"(?i)(fs\.readFile|fs\.writeFile|path\.join|fs\.createReadStream)\s*\(.*req\.(body|params|query)"))
                findings.Add(Rule.Make("SEC009_PATH_TRAVERSAL",
                    "CWE-22: File path from request — normalize with path.resolve and validate within allowed directory.", ln, len, "High", "javascript", filePath, 0.88));

            // Hardcoded secrets
            if (Regex.IsMatch(line, @"(?i)(api_?key|secret|password|token)\s*[:=]\s*[`'""][^`'""]{8,}[`'""]"))
                findings.Add(Rule.Make("SEC001_HARDCODED_SECRET",
                    "CWE-798: Hardcoded secret — use process.env and a .env library such as dotenv.", ln, len, "High", "javascript", filePath, 0.88));

            // SSRF — fetch / axios / request with user input
            if (Regex.IsMatch(line, @"(?i)(fetch|axios\.(get|post)|request)\s*\(\s*(req\.|user|url\s*\+|`.*\$\{url)"))
                findings.Add(Rule.Make("SEC010_SSRF",
                    "CWE-918: Outbound HTTP request with user-controlled URL — validate against an allowlist.", ln, len, "High", "javascript", filePath, 0.82));

            // ReDoS — catastrophic regex
            if (Regex.IsMatch(line, @"new RegExp\s*\(.*req\.|new RegExp\s*\(.*input"))
                findings.Add(Rule.Make("SEC019_REDOS",
                    "CWE-1333: User-supplied RegExp can cause catastrophic backtracking — use a safe regex library or allowlist.", ln, len, "Medium", "javascript", filePath, 0.80));
        }

        return findings;
    }
}

// ══════════════════════════════════════════════════════════════════════════════
//  HTML — Expert Security Analyzer
//  Attack surface: XSS (inline script, event handlers, href=javascript:),
//  CSP absence, Mixed content, iframe injection, form action hijack
// ══════════════════════════════════════════════════════════════════════════════
public class HtmlSecurityAnalyzer : SecurityAnalyzer
{
    public override string Language => "html";

    public override IReadOnlyList<SecurityFinding> Analyze(string filePath, string codeContent)
    {
        var findings = new List<SecurityFinding>();
        var lines    = codeContent.Split('\n');
        bool hasCsp  = Regex.IsMatch(codeContent, @"(?i)Content-Security-Policy|<meta[^>]+http-equiv\s*=\s*""Content-Security-Policy""");

        for (int i = 0; i < lines.Length; i++)
        {
            string raw  = lines[i];
            string line = raw.Trim();
            int    ln   = i + 1;
            int    len  = raw.Length;

            // Inline event handlers (onclick, onerror, onload, etc.)
            if (Regex.IsMatch(line, @"(?i)\bon\w+\s*=\s*['""].*['""]"))
                findings.Add(Rule.Make("SEC011_XSS_INLINE_EVENT",
                    "CWE-79: Inline event handler in HTML — move JS to external script with addEventListener instead.",
                    ln, len, "High", "html", filePath, 0.85));

            // javascript: href
            if (Regex.IsMatch(line, @"(?i)href\s*=\s*['""]javascript:"))
                findings.Add(Rule.Make("SEC011_XSS_JAVASCRIPT_HREF",
                    "CWE-79: href='javascript:...' allows XSS if user-controlled — use button with addEventListener.",
                    ln, len, "Critical", "html", filePath, 0.95));

            // script src from unknown origin
            if (Regex.IsMatch(line, @"(?i)<script[^>]+src\s*=\s*['""]http://"))
                findings.Add(Rule.Make("SEC020_MIXED_CONTENT",
                    "CWE-319: Script loaded over HTTP (not HTTPS) — all resources must use HTTPS.",
                    ln, len, "High", "html", filePath, 0.92));

            // eval in script block
            if (Regex.IsMatch(line, @"\beval\s*\("))
                findings.Add(Rule.Make("SEC004_INSECURE_EVAL",
                    "CWE-95: eval() in HTML script — replace with safe JSON.parse or structured logic.",
                    ln, len, "Critical", "html", filePath, 0.93));

            // innerHTML in inline script
            if (Regex.IsMatch(line, @"\.innerHTML\s*="))
                findings.Add(Rule.Make("SEC011_XSS_INNERHTML",
                    "CWE-79: innerHTML assignment in HTML script block — use textContent or DOMPurify.",
                    ln, len, "High", "html", filePath, 0.88));

            // iframe with src from variable / javascript:
            if (Regex.IsMatch(line, @"(?i)<iframe[^>]+src\s*=\s*['""]javascript:") ||
                Regex.IsMatch(line, @"(?i)<iframe[^>]+srcdoc\s*="))
                findings.Add(Rule.Make("SEC021_IFRAME_INJECTION",
                    "CWE-79: iframe with javascript: src or srcdoc enables arbitrary content injection.",
                    ln, len, "Critical", "html", filePath, 0.90));

            // Missing CSP (report once per file)
            if (i == 0 && !hasCsp && codeContent.Contains("<!DOCTYPE"))
                findings.Add(Rule.Make("SEC022_MISSING_CSP",
                    "CWE-1021: No Content-Security-Policy header/meta detected — add CSP to mitigate XSS.",
                    1, 1, "Medium", "html", filePath, 0.80));
        }

        return findings;
    }
}

// ══════════════════════════════════════════════════════════════════════════════
//  SOLIDITY — Expert Security Analyzer
//  Attack surface: Reentrancy, tx.origin auth, Integer overflow (< 0.8),
//  Delegatecall injection, Unchecked call return, Self-destruct,
//  Timestamp dependence, Hardcoded ETH address, Access control
// ══════════════════════════════════════════════════════════════════════════════
public class SoliditySecurityAnalyzer : SecurityAnalyzer
{
    public override string Language => "solidity";

    public override IReadOnlyList<SecurityFinding> Analyze(string filePath, string codeContent)
    {
        var findings  = new List<SecurityFinding>();
        var lines     = codeContent.Split('\n');

        // Detect pragma version for overflow check
        var pragmaMatch = Regex.Match(codeContent, @"pragma\s+solidity\s+[\^~]?0\.([0-9]+)");
        bool isPreSafe  = pragmaMatch.Success && int.Parse(pragmaMatch.Groups[1].Value) < 8;

        for (int i = 0; i < lines.Length; i++)
        {
            string raw  = lines[i];
            string line = raw.Trim();
            int    ln   = i + 1;
            int    len  = raw.Length;

            // Reentrancy — state change AFTER external call
            if (Regex.IsMatch(line, @"(?i)\.(call|transfer|send)\s*\{?\s*value") ||
                Regex.IsMatch(line, @"(?i)(address\s*\().*\)\.call"))
            {
                // Check if state is modified after in the same or next few lines
                string context = string.Join("\n", lines.Skip(i).Take(5));
                if (Regex.IsMatch(context, @"(?i)(balances|amounts|state)\s*[\[\(].*\]\s*[-+]?=|=\s*0;"))
                    findings.Add(Rule.Make("SEC023_REENTRANCY",
                        "CWE-841: Reentrancy — external call made before state update. Follow Checks-Effects-Interactions pattern and use ReentrancyGuard.",
                        ln, len, "Critical", "solidity", filePath, 0.92));
                else
                    findings.Add(Rule.Make("SEC023_REENTRANCY_RISK",
                        "CWE-841: External call detected — verify state is updated BEFORE the call to prevent reentrancy.",
                        ln, len, "High", "solidity", filePath, 0.78));
            }

            // tx.origin authentication bypass
            if (Regex.IsMatch(line, @"\btx\.origin\b"))
                findings.Add(Rule.Make("SEC024_TX_ORIGIN",
                    "CWE-290: tx.origin authentication is bypassable via phishing contracts — use msg.sender instead.",
                    ln, len, "Critical", "solidity", filePath, 0.97));

            // Integer overflow/underflow (only relevant below 0.8.0)
            if (isPreSafe &&
                (Regex.IsMatch(line, @"[-+*]=") || Regex.IsMatch(line, @"\w+\s*[-+*]\s*\w+")) &&
                !line.StartsWith("//") && !line.StartsWith("*") &&
                !codeContent.Contains("SafeMath"))
                findings.Add(Rule.Make("SEC025_INTEGER_OVERFLOW",
                    "CWE-190: Integer overflow/underflow in Solidity <0.8.0 without SafeMath — upgrade to >=0.8.0 or use SafeMath.",
                    ln, len, "Critical", "solidity", filePath, 0.90));

            // Unchecked low-level call return value
            if (Regex.IsMatch(line, @"(?i)\.(call|send)\s*[\(\{]") &&
                !lines.Take(i + 3).Any(l => Regex.IsMatch(l, @"(?i)require|revert|assert")))
                findings.Add(Rule.Make("SEC026_UNCHECKED_CALL",
                    "CWE-252: Return value of .call()/.send() not checked — wrap in require(success, 'Transfer failed').",
                    ln, len, "High", "solidity", filePath, 0.85));

            // delegatecall injection
            if (Regex.IsMatch(line, @"(?i)\.delegatecall\s*\("))
                findings.Add(Rule.Make("SEC027_DELEGATECALL",
                    "CWE-20: delegatecall to user-supplied address allows storage hijacking — validate target address strictly.",
                    ln, len, "Critical", "solidity", filePath, 0.93));

            // selfdestruct
            if (Regex.IsMatch(line, @"(?i)\bselfdestruct\s*\("))
                findings.Add(Rule.Make("SEC028_SELFDESTRUCT",
                    "CWE-670: selfdestruct() in contract — ensure it is protected by onlyOwner or multisig access control.",
                    ln, len, "High", "solidity", filePath, 0.88));

            // Timestamp dependence
            if (Regex.IsMatch(line, @"(?i)\bblock\.timestamp\b|\bnow\b") &&
                Regex.IsMatch(line, @"(?i)(require|if|==|<|>)"))
                findings.Add(Rule.Make("SEC029_TIMESTAMP_DEPENDENCE",
                    "CWE-807: block.timestamp can be manipulated by miners ±15 seconds — avoid for randomness or exact timing.",
                    ln, len, "Medium", "solidity", filePath, 0.85));

            // Missing access control on sensitive functions
            if (Regex.IsMatch(line, @"(?i)function\s+\w+.*public") &&
                Regex.IsMatch(line, @"(?i)(withdraw|mint|burn|transfer|upgrade|setOwner)") &&
                !Regex.IsMatch(line, @"(?i)(onlyOwner|onlyAdmin|require|modifier)"))
                findings.Add(Rule.Make("SEC030_MISSING_ACCESS_CONTROL",
                    "CWE-284: Sensitive public function without access modifier — add onlyOwner/role check.",
                    ln, len, "Critical", "solidity", filePath, 0.88));

            // Hardcoded Ether value
            if (Regex.IsMatch(line, @"(?i)\b\d+\s*(ether|wei|finney)\b"))
                findings.Add(Rule.Make("SEC031_HARDCODED_ETHER",
                    "Best practice: Hardcoded Ether amount — consider making it a configurable parameter.",
                    ln, len, "Low", "solidity", filePath, 0.72));
        }

        return findings;
    }
}

// ══════════════════════════════════════════════════════════════════════════════
//  GO — Expert Security Analyzer
// ══════════════════════════════════════════════════════════════════════════════
public class GoSecurityAnalyzer : SecurityAnalyzer
{
    public override string Language => "go";

    public override IReadOnlyList<SecurityFinding> Analyze(string filePath, string codeContent)
    {
        var findings = new List<SecurityFinding>();
        var lines    = codeContent.Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string raw  = lines[i];
            string line = raw.Trim();
            int    ln   = i + 1;
            int    len  = raw.Length;

            // SQL injection — fmt.Sprintf into query
            if (Regex.IsMatch(line, @"(?i)(db\.Query|db\.Exec|tx\.Query|tx\.Exec)\s*\(") &&
                Regex.IsMatch(line, @"(?i)fmt\.Sprintf|fmt\.Printf|\+\s*\w+"))
                findings.Add(Rule.Make("SEC002_SQL_INJECTION",
                    "CWE-89: SQL built with fmt.Sprintf/concatenation — use db.Query with ? placeholders and separate args.",
                    ln, len, "Critical", "go", filePath, 0.93));

            // Command injection — exec.Command with user input via fmt.Sprintf
            if (Regex.IsMatch(line, @"(?i)exec\.Command\s*\(") &&
                Regex.IsMatch(line, @"(?i)fmt\.Sprintf|r\.(FormValue|URL\.Query|Body)"))
                findings.Add(Rule.Make("SEC007_COMMAND_INJECTION",
                    "CWE-78: exec.Command with user-derived input — pass arguments as separate strings, not shell string.",
                    ln, len, "Critical", "go", filePath, 0.90));

            // Hardcoded secret
            if (Regex.IsMatch(line, @"(?i)(apiKey|secret|password|token)\s*:?=\s*""[^""]{8,}"""))
                findings.Add(Rule.Make("SEC001_HARDCODED_SECRET",
                    "CWE-798: Hardcoded secret — use os.Getenv or a secrets manager.",
                    ln, len, "High", "go", filePath, 0.88));

            // Weak crypto
            if (Regex.IsMatch(line, @"(?i)md5\.New\(\)|sha1\.New\(\)|crypto\/md5|crypto\/sha1"))
                findings.Add(Rule.Make("SEC003_WEAK_CRYPTO",
                    "CWE-327: MD5/SHA1 deprecated for security — use crypto/sha256 or golang.org/x/crypto/bcrypt.",
                    ln, len, "High", "go", filePath, 0.93));

            // TLS InsecureSkipVerify
            if (Regex.IsMatch(line, @"(?i)InsecureSkipVerify\s*:\s*true"))
                findings.Add(Rule.Make("SEC032_TLS_SKIP_VERIFY",
                    "CWE-295: InsecureSkipVerify=true disables TLS certificate validation — never use in production.",
                    ln, len, "Critical", "go", filePath, 0.98));

            // Path traversal
            if (Regex.IsMatch(line, @"(?i)(os\.Open|ioutil\.ReadFile|os\.ReadFile)\s*\(.*r\.(FormValue|URL|Body)"))
                findings.Add(Rule.Make("SEC009_PATH_TRAVERSAL",
                    "CWE-22: File path from HTTP request — use filepath.Clean and validate within allowed base directory.",
                    ln, len, "High", "go", filePath, 0.85));

            // SSRF — http.Get with user input
            if (Regex.IsMatch(line, @"(?i)http\.(Get|Post)\s*\(") &&
                Regex.IsMatch(line, @"(?i)r\.(FormValue|URL\.Query|Body)|fmt\.Sprintf"))
                findings.Add(Rule.Make("SEC010_SSRF",
                    "CWE-918: HTTP request to user-supplied URL — validate against an allowlist of permitted hosts.",
                    ln, len, "High", "go", filePath, 0.82));

            // Goroutine data race — global mutation without mutex
            if (Regex.IsMatch(line, @"(?i)go\s+func\s*\(\s*\)") &&
                Regex.IsMatch(string.Join("\n", lines.Skip(i).Take(10)), @"(?i)[a-zA-Z_]\w*\s*[+\-]?="))
                findings.Add(Rule.Make("SEC033_DATA_RACE",
                    "CWE-362: Goroutine modifying shared state without synchronization — use sync.Mutex or channels.",
                    ln, len, "High", "go", filePath, 0.75));
        }

        return findings;
    }
}

// ══════════════════════════════════════════════════════════════════════════════
//  KOTLIN — Expert Security Analyzer
// ══════════════════════════════════════════════════════════════════════════════
public class KotlinSecurityAnalyzer : SecurityAnalyzer
{
    public override string Language => "kotlin";

    public override IReadOnlyList<SecurityFinding> Analyze(string filePath, string codeContent)
    {
        var findings = new List<SecurityFinding>();
        var lines    = codeContent.Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string raw  = lines[i];
            string line = raw.Trim();
            int    ln   = i + 1;
            int    len  = raw.Length;

            // SQL injection (Kotlin JDBC / Exposed / Room raw query)
            if (Regex.IsMatch(line, @"(?i)(rawQuery|execSQL|createStatement\(\)\.execute|query\s*=\s*""|\$\{[^}]+\}\s*SQL)") &&
                Regex.IsMatch(line, @"\$\{|\+\s*\w+"))
                findings.Add(Rule.Make("SEC002_SQL_INJECTION",
                    "CWE-89: SQL string interpolation in Kotlin — use parameterized queries or Room @Query with args.",
                    ln, len, "Critical", "kotlin", filePath, 0.92));

            // Hardcoded secret
            if (Regex.IsMatch(line, @"(?i)(apiKey|secret|password|token)\s*=\s*""[^""]{8,}"""))
                findings.Add(Rule.Make("SEC001_HARDCODED_SECRET",
                    "CWE-798: Hardcoded secret — use BuildConfig fields or Android EncryptedSharedPreferences.",
                    ln, len, "High", "kotlin", filePath, 0.88));

            // Logging sensitive data
            if (Regex.IsMatch(line, @"(?i)Log\.(d|e|i|v|w)\s*\(.*\b(password|token|secret|key)\b"))
                findings.Add(Rule.Make("SEC034_LOG_SENSITIVE",
                    "CWE-532: Sensitive data in Android log — never log credentials; logs are accessible via adb logcat.",
                    ln, len, "High", "kotlin", filePath, 0.90));

            // Weak crypto
            if (Regex.IsMatch(line, @"(?i)getInstance\s*\(\s*""(MD5|SHA-1|DES|RC4|ECB)"""))
                findings.Add(Rule.Make("SEC003_WEAK_CRYPTO",
                    "CWE-327: Weak algorithm — use AES/GCM/NoPadding or SHA-256 minimum.",
                    ln, len, "High", "kotlin", filePath, 0.93));

            // Implicit PendingIntent (allows intent hijacking on Android)
            if (Regex.IsMatch(line, @"(?i)PendingIntent\.(getActivity|getService|getBroadcast)") &&
                !line.Contains("FLAG_IMMUTABLE") && !line.Contains("FLAG_MUTABLE"))
                findings.Add(Rule.Make("SEC035_IMPLICIT_PENDING_INTENT",
                    "CWE-925: PendingIntent without FLAG_IMMUTABLE — add FLAG_IMMUTABLE to prevent intent hijacking (Android API 31+).",
                    ln, len, "High", "kotlin", filePath, 0.88));
        }

        return findings;
    }
}

// ══════════════════════════════════════════════════════════════════════════════
//  SWIFT — Expert Security Analyzer
// ══════════════════════════════════════════════════════════════════════════════
public class SwiftSecurityAnalyzer : SecurityAnalyzer
{
    public override string Language => "swift";

    public override IReadOnlyList<SecurityFinding> Analyze(string filePath, string codeContent)
    {
        var findings = new List<SecurityFinding>();
        var lines    = codeContent.Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string raw  = lines[i];
            string line = raw.Trim();
            int    ln   = i + 1;
            int    len  = raw.Length;

            // Hardcoded secret
            if (Regex.IsMatch(line, @"(?i)(apiKey|secret|password|token)\s*=\s*""[^""]{8,}"""))
                findings.Add(Rule.Make("SEC001_HARDCODED_SECRET",
                    "CWE-798: Hardcoded secret — use Keychain Services API for iOS secrets.",
                    ln, len, "High", "swift", filePath, 0.88));

            // NSLog sensitive data
            if (Regex.IsMatch(line, @"(?i)NSLog\s*\(.*\b(password|token|secret|key)\b") ||
                Regex.IsMatch(line, @"(?i)print\s*\(.*\b(password|token|secret)\b"))
                findings.Add(Rule.Make("SEC034_LOG_SENSITIVE",
                    "CWE-532: Sensitive data logged — remove before shipping; use os.log with privacy levels.",
                    ln, len, "High", "swift", filePath, 0.88));

            // SQL injection — SQLite raw string
            if (Regex.IsMatch(line, @"(?i)(sqlite3_exec|sqlite3_prepare)\s*\(") &&
                (line.Contains("\\(") || line.Contains(" + ")))
                findings.Add(Rule.Make("SEC002_SQL_INJECTION",
                    "CWE-89: SQLite query built with string interpolation — use sqlite3_bind_* with ? parameters.",
                    ln, len, "Critical", "swift", filePath, 0.90));

            // Force unwrap on URL from user input
            if (Regex.IsMatch(line, @"URL\s*\(string:\s*\w+\)!") &&
                Regex.IsMatch(string.Join("\n", lines.Take(i + 1)), @"(?i)(request|input|param)"))
                findings.Add(Rule.Make("SEC036_FORCED_UNWRAP",
                    "CWE-476: Force-unwrapping user-supplied URL crashes app — use guard let + URL validation.",
                    ln, len, "Medium", "swift", filePath, 0.80));

            // ATS bypass — NSAllowsArbitraryLoads
            if (Regex.IsMatch(line, @"(?i)NSAllowsArbitraryLoads.*true"))
                findings.Add(Rule.Make("SEC037_ATS_BYPASS",
                    "CWE-319: NSAllowsArbitraryLoads disables Apple Transport Security — remove before App Store submission.",
                    ln, len, "High", "swift", filePath, 0.95));

            // Weak random — arc4random / rand()
            if (Regex.IsMatch(line, @"\barc4random\b|\brand\s*\(\s*\)"))
                findings.Add(Rule.Make("SEC038_WEAK_RANDOM",
                    "CWE-338: arc4random/rand is not cryptographically secure — use SecRandomCopyBytes for security-sensitive values.",
                    ln, len, "Medium", "swift", filePath, 0.85));
        }

        return findings;
    }
}

// ══════════════════════════════════════════════════════════════════════════════
//  C / C++ — Expert Security Analyzer
// ══════════════════════════════════════════════════════════════════════════════
public class CppSecurityAnalyzer : SecurityAnalyzer
{
    public override string Language => "cpp";

    public override IReadOnlyList<SecurityFinding> Analyze(string filePath, string codeContent)
    {
        var findings = new List<SecurityFinding>();
        var lines    = codeContent.Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string raw  = lines[i];
            string line = raw.Trim();
            int    ln   = i + 1;
            int    len  = raw.Length;

            // Buffer overflow — gets / strcpy / sprintf / strcat
            if (Regex.IsMatch(line, @"\b(gets|strcpy|strcat|sprintf|vsprintf|scanf)\s*\("))
                findings.Add(Rule.Make("SEC039_BUFFER_OVERFLOW",
                    "CWE-120: Unsafe C string function — replace gets→fgets, strcpy→strncpy/strlcpy, sprintf→snprintf.",
                    ln, len, "Critical", "cpp", filePath, 0.97));

            // Use-after-free risk — free/delete then access
            if (Regex.IsMatch(line, @"\bfree\s*\(|delete\s+\w+") &&
                !lines.Skip(i).Take(3).Any(l => Regex.IsMatch(l, @"=\s*NULL|=\s*nullptr")))
                findings.Add(Rule.Make("SEC040_USE_AFTER_FREE",
                    "CWE-416: Pointer not nulled after free/delete — set to nullptr immediately after deallocation.",
                    ln, len, "High", "cpp", filePath, 0.82));

            // Integer overflow — signed arithmetic into allocation
            if (Regex.IsMatch(line, @"(?i)(malloc|calloc|alloca|new)\s*\([^)]*\+") &&
                !line.Contains("size_t") && !line.Contains("uint"))
                findings.Add(Rule.Make("SEC025_INTEGER_OVERFLOW",
                    "CWE-190: Signed arithmetic in allocation size can overflow — use size_t and check for overflow before alloc.",
                    ln, len, "High", "cpp", filePath, 0.85));

            // Format string vulnerability
            if (Regex.IsMatch(line, @"\b(printf|fprintf|sprintf|snprintf|syslog)\s*\(\s*\w+[^,""']"))
                findings.Add(Rule.Make("SEC041_FORMAT_STRING",
                    "CWE-134: User-controlled format string in printf family — always use a literal format: printf(\"%s\", userInput).",
                    ln, len, "Critical", "cpp", filePath, 0.90));

            // Race condition — access to shared variable in thread without lock
            if (Regex.IsMatch(line, @"(?i)(pthread_create|std::thread|std::async)") &&
                !Regex.IsMatch(string.Join("\n", lines), @"(?i)(mutex|lock|atomic)"))
                findings.Add(Rule.Make("SEC033_DATA_RACE",
                    "CWE-362: Thread spawned without apparent synchronization — protect shared state with std::mutex.",
                    ln, len, "High", "cpp", filePath, 0.78));

            // Hardcoded secret
            if (Regex.IsMatch(line, @"(?i)(password|api_key|secret)\s*=\s*""[^""]{6,}"""))
                findings.Add(Rule.Make("SEC001_HARDCODED_SECRET",
                    "CWE-798: Hardcoded credential — read from config file or environment variable.",
                    ln, len, "High", "cpp", filePath, 0.85));
        }

        return findings;
    }
}

// ══════════════════════════════════════════════════════════════════════════════
//  SCALA — Expert Security Analyzer
// ══════════════════════════════════════════════════════════════════════════════
public class ScalaSecurityAnalyzer : SecurityAnalyzer
{
    public override string Language => "scala";

    public override IReadOnlyList<SecurityFinding> Analyze(string filePath, string codeContent)
    {
        var findings = new List<SecurityFinding>();
        var lines    = codeContent.Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string raw  = lines[i];
            string line = raw.Trim();
            int    ln   = i + 1;
            int    len  = raw.Length;

            if (Regex.IsMatch(line, @"(?i)(sql|sqlu|fr)\s*['""'].*\$\{|sql\s*['""'].*\+"))
                findings.Add(Rule.Make("SEC002_SQL_INJECTION",
                    "CWE-89: SQL interpolation in Scala - use Doobie fr or Slick parameterized fragments.",
                    ln, len, "Critical", "scala", filePath, 0.90));

            // Scala XML XXE
            if (Regex.IsMatch(line, @"(?i)scala\.xml\.(XML\.load|XML\.loadString)"))
                findings.Add(Rule.Make("SEC008_XXE",
                    "CWE-611: scala.xml.XML is XXE-vulnerable — configure XMLInputFactory with XXE protection.",
                    ln, len, "High", "scala", filePath, 0.88));

            // Hardcoded secret
            if (Regex.IsMatch(line, @"(?i)(secret|password|apiKey|token)\s*=\s*""[^""]{6,}"""))
                findings.Add(Rule.Make("SEC001_HARDCODED_SECRET",
                    "CWE-798: Hardcoded secret — use Typesafe Config with environment variable substitution.",
                    ln, len, "High", "scala", filePath, 0.87));
        }

        return findings;
    }
}

// ══════════════════════════════════════════════════════════════════════════════
//  SHELL / BASH — Expert Security Analyzer
// ══════════════════════════════════════════════════════════════════════════════
public class ShellSecurityAnalyzer : SecurityAnalyzer
{
    public override string Language => "shell";

    public override IReadOnlyList<SecurityFinding> Analyze(string filePath, string codeContent)
    {
        var findings = new List<SecurityFinding>();
        var lines    = codeContent.Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string raw  = lines[i];
            string line = raw.Trim();
            int    ln   = i + 1;
            int    len  = raw.Length;

            // Command injection via unquoted variable in eval
            if (Regex.IsMatch(line, @"\beval\s+\$[A-Z_a-z]"))
                findings.Add(Rule.Make("SEC004_EVAL_INJECTION",
                    "CWE-78: eval with unquoted variable in Bash — avoid eval; if required, quote and validate input first.",
                    ln, len, "Critical", "shell", filePath, 0.93));

            // Unquoted variable used in command (word splitting)
            if (Regex.IsMatch(line, @"\bcurl\b.*\$[A-Z_a-z]+") && !line.Contains("\"$"))
                findings.Add(Rule.Make("SEC007_COMMAND_INJECTION",
                    "CWE-78: Unquoted variable in curl command — always quote: \"$VAR\" to prevent word splitting.",
                    ln, len, "High", "shell", filePath, 0.82));

            // Hardcoded secret in script
            if (Regex.IsMatch(line, @"(?i)(PASSWORD|API_KEY|SECRET|TOKEN)\s*=\s*['""][^'""]{6,}['""]"))
                findings.Add(Rule.Make("SEC001_HARDCODED_SECRET",
                    "CWE-798: Hardcoded secret in shell script — use environment variables or a secrets vault.",
                    ln, len, "High", "shell", filePath, 0.90));

            // World-writable script
            if (Regex.IsMatch(line, @"chmod\s+(777|a\+w|o\+w)"))
                findings.Add(Rule.Make("SEC042_WORLD_WRITABLE",
                    "CWE-732: chmod 777 makes file writable by any user — use restrictive permissions (755 max for scripts).",
                    ln, len, "High", "shell", filePath, 0.90));

            // wget/curl piped to shell — remote code execution
            if (Regex.IsMatch(line, @"(?i)(curl|wget)\s+.*\|\s*(bash|sh|zsh|dash)"))
                findings.Add(Rule.Make("SEC043_CURL_PIPE_SHELL",
                    "CWE-494: Downloading and executing remote script — verify integrity with SHA256 checksum before execution.",
                    ln, len, "Critical", "shell", filePath, 0.95));
        }

        return findings;
    }
}

// ══════════════════════════════════════════════════════════════════════════════
//  SQL — Expert Security Analyzer
// ══════════════════════════════════════════════════════════════════════════════
public class SqlSecurityAnalyzer : SecurityAnalyzer
{
    public override string Language => "sql";

    public override IReadOnlyList<SecurityFinding> Analyze(string filePath, string codeContent)
    {
        var findings = new List<SecurityFinding>();
        var lines    = codeContent.Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string raw  = lines[i];
            string line = raw.Trim();
            int    ln   = i + 1;
            int    len  = raw.Length;

            // Dynamic SQL with EXEC / sp_executesql without params
            if (Regex.IsMatch(line, @"(?i)\bEXEC\s*\(\s*@") ||
                (Regex.IsMatch(line, @"(?i)EXEC\s+sp_executesql") && !line.Contains("@param")))
                findings.Add(Rule.Make("SEC002_SQL_INJECTION",
                    "CWE-89: Dynamic SQL execution — use sp_executesql with typed parameters, not string concatenation.",
                    ln, len, "Critical", "sql", filePath, 0.90));

            // GRANT ALL PRIVILEGES
            if (Regex.IsMatch(line, @"(?i)GRANT\s+ALL\s+PRIVILEGES"))
                findings.Add(Rule.Make("SEC044_EXCESSIVE_PRIVILEGE",
                    "CWE-250: GRANT ALL PRIVILEGES — follow least-privilege principle and grant only required permissions.",
                    ln, len, "High", "sql", filePath, 0.92));

            // Storing password in plaintext
            if (Regex.IsMatch(line, @"(?i)(password|passwd)\s+VARCHAR|TEXT") &&
                !Regex.IsMatch(codeContent, @"(?i)(hash|bcrypt|argon|pbkdf)"))
                findings.Add(Rule.Make("SEC045_PLAINTEXT_PASSWORD",
                    "CWE-256: Password column without evident hashing — store only bcrypt/Argon2 hash, never plaintext.",
                    ln, len, "Critical", "sql", filePath, 0.85));
        }

        return findings;
    }
}

// ══════════════════════════════════════════════════════════════════════════════
//  GENERIC FALLBACK — Covers remaining 40+ languages with universal patterns
//  (Dockerfile, YAML secrets, Terraform, PowerShell, Perl, etc.)
// ══════════════════════════════════════════════════════════════════════════════
public class GenericExpertSecurityAnalyzer : SecurityAnalyzer
{
    public override string Language => "generic";

    public override IReadOnlyList<SecurityFinding> Analyze(string filePath, string codeContent)
    {
        var findings = new List<SecurityFinding>();
        var lines    = codeContent.Split('\n');
        string ext   = System.IO.Path.GetExtension(filePath).ToLowerInvariant();

        for (int i = 0; i < lines.Length; i++)
        {
            string raw  = lines[i];
            string line = raw.Trim();
            int    ln   = i + 1;
            int    len  = raw.Length;

            // Universal: hardcoded secrets (any language, using token prefix + entropy gate)
            if (Rule.HasHardcodedCredential(line))
                findings.Add(Rule.Make("SEC001_HARDCODED_SECRET",
                    "CWE-798: Hardcoded secret/credential detected — use environment variables or a secrets management system.",
                    ln, len, "CRITICAL", ext.TrimStart('.') is { Length: > 0 } l ? l : "generic", filePath, 0.95));

            // Dockerfile specific — ADD with URL (non-verifiable remote content)
            if (ext == "" && Regex.IsMatch(filePath, @"(?i)dockerfile"))
            {
                if (Regex.IsMatch(line, @"(?i)^ADD\s+https?://"))
                    findings.Add(Rule.Make("SEC046_DOCKERFILE_ADD_URL",
                        "CWE-494: Dockerfile ADD with URL — use COPY + curl with SHA256 verification or multi-stage build instead.",
                        ln, len, "High", "dockerfile", filePath, 0.88));

                if (Regex.IsMatch(line, @"(?i)^FROM\s+\w+\s*$") && !line.Contains(":"))
                    findings.Add(Rule.Make("SEC047_UNPINNED_IMAGE",
                        "Best practice: Docker image without tag/SHA digest — pin to a specific version for reproducible builds.",
                        ln, len, "Medium", "dockerfile", filePath, 0.80));

                if (Regex.IsMatch(line, @"(?i)USER\s+root") || (!Regex.IsMatch(codeContent, @"(?i)\bUSER\b") && codeContent.Length > 100))
                    findings.Add(Rule.Make("SEC048_DOCKER_ROOT",
                        "CWE-250: Container runs as root — add USER directive with non-root UID for least privilege.",
                        ln, len, "High", "dockerfile", filePath, 0.85));
            }

            // YAML/K8s — privileged container
            if ((ext == ".yaml" || ext == ".yml") && Regex.IsMatch(line, @"(?i)privileged\s*:\s*true"))
                findings.Add(Rule.Make("SEC049_K8S_PRIVILEGED",
                    "CWE-250: Kubernetes privileged:true gives full host access — remove unless strictly required.",
                    ln, len, "Critical", "yaml", filePath, 0.95));

            // PowerShell — execution policy bypass
            if (ext == ".ps1" && Regex.IsMatch(line, @"(?i)Set-ExecutionPolicy\s+Bypass|Set-ExecutionPolicy\s+Unrestricted"))
                findings.Add(Rule.Make("SEC050_PS_EXEC_BYPASS",
                    "CWE-693: PowerShell execution policy bypass — use AllSigned or RemoteSigned policy.",
                    ln, len, "High", "powershell", filePath, 0.90));

            // Perl — eval with user input
            if (ext == ".pl" && Regex.IsMatch(line, @"\beval\s*\$"))
                findings.Add(Rule.Make("SEC004_EVAL_INJECTION",
                    "CWE-95: Perl eval with variable — taint-check all inputs and avoid eval for dispatch.",
                    ln, len, "Critical", "perl", filePath, 0.90));
        }

        return findings;
    }
}
