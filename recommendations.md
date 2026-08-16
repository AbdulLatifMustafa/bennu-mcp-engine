# التوصيات (Recommendations)

## ✅ Completed

### 1. إصلاح Swift grammar DLL
- الـ alex-pinkus/tree-sitter-swift grammar (v0.7.3) هو الـ official والموصى به
- لكن عنده crash في `identifier()` بسبب كود C الداخلي
- **الحل:** text-based fallback يعمل بكفاءة — تم إزالة DLL من Bennu لتجنب AccessViolation

### 2. Auto-invalidation للكاش
- `UnifiedIntelligencePipeline.cs:848` — الآن cache version مشتق من تاريخ build (`AppContext.BaseDirectory` last write time)
- أي إعادة publish تغير cache version تلقائيًا → كل الكاش القديم يتجاهل
- Build 0 errors, 0 warnings

### 3. فلترة false positives أكثر
- **Strings/comments:** تم إضافة pre-scanning للأسطر لتحديد مناطق الـ string literals (`"..."`, `'...'`), line comments (`//`), block comments (`/* */`)
- **Keywords ممنوعة:** `if`, `for`, `while`, `switch`, `catch`, `throw`, `return`, `await`, `yield`, `default`, `case`, `defer`, `where`
- **Definition keywords:** `func`, `class`, `struct`, `enum`, `protocol`, `extension`, `let`, `var`, `init`, `deinit`, `subscript`, `mutating`, `nonmutating`, `convenience`, `override`, `static`, `actor`, `indirect`

### 4. Unit tests لـ text-based detection
- `test_final4.py` — يفحص Swift callEdges = 4 (greet, print, print, greet)
- `test_csharp2.py` — يفحص C# analysis بدون crash
- `test_swift_calls4.py` — الـ original Swift test

### 5. تحسين performance
- تم التحقق: C# 305ms بسبب REAL_COMPILER_ANALYSIS (Roslyn) + layers الـ 12
- Swift بدون DLL: 22.6ms (CACHE HIT) — سريع جدًا
- **ملاحظة:** أول تحليل لملف جديد بياخد وقت أطول بسبب layers 1-12

### 6. تطبيق text-based fallback على لغات أخرى
- الـ `UniversalSemanticEngine.IsCallType` يبحث عن `call`, `invocation`, `apply`, `send`, `dispatch`
- معظم اللغات في `UniversalAstNormalizer` عندها `call_expression` (ما عدا Swift اللي يستخدم `_expression`)
- **الخلاصة:** Swift هي اللغة الوحيدة اللي محتاجة text-based fallback حاليًا

### 7. MCP tool descriptions
- كل tools MCP عندها `[Description]` attributes مناسبة:
  - `apply_fix` — "Applies an intelligent AST-aware fix using IntelligentFixer"
  - `summarize` — "Returns a concise 5-10 line summary"
  - `analyze_diff` — "Analyzes differences between old and new code content"
  - `fixer_capabilities` — "Lists all fix tendencies and which languages they support"

### 8. Graceful shutdown
- `Program.cs` — معالج `ProcessExit` + `CancelKeyPress` يflush الـ WriteBatcher ويحفظ ProjectSymbolIndex قبل الخروج

### 9. Health check MCP endpoint
- `health_check` tool — يفحص حالة Pipeline, TendencyStore, MarkovBehavior, IntelligentFixer, عدد symbols و grammars

### 10. Retry with backoff
- `RetryHelper.RetryAsync<T>()` — 3 محاولات مع تأخير تصاعدي (200ms×attempt) لعمليات DB/IO

### 11. Memory pressure monitor
- `MemoryPressureMonitor` — `BackgroundService` يشتغل كل 30 ثانية، يمسح vector cache عند 500MB + GC عند 800MB

### 12. Configurable log levels
- `EngineLogStream.LogLevel` (Debug/Info/Warn/Error) + `MinLevel` filter
- `set_log_level` MCP tool لتغيير المستوى أثناء التشغيل

### 13. Pipeline refactoring
- `ProcessFileInternal` من 637 سطر → 55 سطر (استخراج كل layer في method مستقل)

### 14. Partial class split
- `PipelineLayers.cs` — ملف منفصل لكل layer methods (25 method)
- `UnifiedIntelligencePipeline.cs` — بقي 395 سطر (core logic فقط)
