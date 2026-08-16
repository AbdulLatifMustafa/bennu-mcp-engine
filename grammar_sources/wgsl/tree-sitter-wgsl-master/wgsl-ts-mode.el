;; -*- lexical-binding: t; -*-

(require 'treesit)
(eval-when-compile (require 'rx))

(declare-function treesit-parser-create "treesit.c")
(declare-function treesit-induce-sparse-tree "treesit.c")
(declare-function treesit-node-child "treesit.c")
(declare-function treesit-node-child-by-field-name "treesit.c")
(declare-function treesit-node-start "treesit.c")
(declare-function treesit-node-end "treesit.c")
(declare-function treesit-node-type "treesit.c")
(declare-function treesit-search-subtree "treesit.c")

(defvar wgsl-ts-mode--syntax-table
  (let ((table (make-syntax-table)))
    (modify-syntax-entry ?+   "."      table)
    (modify-syntax-entry ?-   "."      table)
    (modify-syntax-entry ?=   "."      table)
    (modify-syntax-entry ?%   "."      table)
    (modify-syntax-entry ?&   "."      table)
    (modify-syntax-entry ?|   "."      table)
    (modify-syntax-entry ?^   "."      table)
    (modify-syntax-entry ?!   "."      table)
    (modify-syntax-entry ?@   "."      table)
    (modify-syntax-entry ?~   "."      table)
    (modify-syntax-entry ?<   "."      table)
    (modify-syntax-entry ?>   "."      table)
    (modify-syntax-entry ?/   ". 124b" table)
    (modify-syntax-entry ?*   ". 23"   table)
    (modify-syntax-entry ?\n  "> b"    table)
    (modify-syntax-entry ?\^m "> b"    table)
    table)
  "Syntax table for `wgsl-ts-mode'.")

(defcustom wgsl-ts-mode-indent-offset 2
  "Number of spaces for each indentation step in `wgsl-ts-mode'."
  :version "29.1"
  :type 'integer
  :safe 'integerp
  :group 'wgsl)

(defvar wgsl-ts-mode--indent-rules
  `((wgsl
     ((parent-is "translation_unit") column-0 0)
     ;; copy from c-ts-mode.el
     ((query "(ERROR (ERROR)) @indent") column-0 0)
     ((node-is ")") parent-bol 0)
     ((node-is "]") parent-bol 0)
     ((node-is "}") parent-bol 0)
     ((node-is "else") parent-bol 0)
     ((node-is "case") parent-bol wgsl-ts-mode-indent-offset)
     ((node-is "default") parent-bol wgsl-ts-mode-indent-offset)
     ;; comments
     ((parent-is "comment") prev-adaptive-prefix 0)
     ;; params
     ((parent-is "param_list") first-sibling 0)
     ((parent-is "argument_expression_list") first-sibling 1)
     ((parent-is "template_list") first-sibling 1)
     ((parent-is "paren_expression") first-sibling 1)
     ;; blocks
     ((parent-is "struct_decl") parent-bol wgsl-ts-mode-indent-offset)
     ((parent-is "loop_statement") parent-bol wgsl-ts-mode-indent-offset)
     ((parent-is "compound_statement") parent-bol wgsl-ts-mode-indent-offset)
     ((parent-is "function_decl") parent-bol 0)
     ;; expressions and something else
     ((parent-is "binary_expression") parent 0)
     ((parent-is "assignment_statement") parent-bol wgsl-ts-mode-indent-offset)
     ((parent-is "return_statement") parent-bol wgsl-ts-mode-indent-offset)
     ((parent-is "const_assert_statement") parent-bol wgsl-ts-mode-indent-offset)
     ((parent-is "update_statement") parent-bol wgsl-ts-mode-indent-offset)
     ((parent-is "variable_statement") parent-bol wgsl-ts-mode-indent-offset)
     ((parent-is "value_statement") parent-bol wgsl-ts-mode-indent-offset)
     ))
  "Tree-sitter indent rules for `wgsl-ts-mode'.")

(defvar wgsl-ts-mode--keywords
  '("alias" "break" "case" "const" "const_assert" "continue"
    "continuing" "default" "diagnostic" "discard" "else"
    "enable" "false" "fn" "for" "if" "let" "loop" "override"
    "requires" "return" "struct" "switch" "true" "var" "while")
  "WGSL keywords for tree-sitter font-locking.")

(defvar wgsl-ts-mode--operators
  '("!"  "!=" "%" "%=" "&" "&=" "&&" "*" "*=" "+" "+=" "," "-" "-="
    "->" "." "/" "/=" ":" ";" "<<" "<" "<="
    "=" "==" ">" ">=" ">>" "@" "^" "^=" "|" "|=" "||")
  "WGSL operators for tree-sitter font-locking.")

(defvar wgsl-ts-mode--builtins
  '(;; Constructor built-in functions
    ;"array" "bool" "f16" "f32" "i32" "mat2x2" "mat2x3" "mat2x4" "mat3x3"
    ;"mat3x3" "mat3x4" "mat4x2" "mat4x3" "mat4x4" "u32" "vec2" "vec3" "vec4"
    ;; Bit reinterpretation built-in functions
    "bitcast"
    ;; Logical built-in functions
    "all" "any" "select"
    ;; Array built-in functions
    "arrayLength"
    ;; Numeric built-in functions
    "abs" "acos" "acosh" "asin" "asinh" "atan" "atanh" "atan2" "ceil" "clamp"
    "cos" "cosh" "countLeadingZeros" "countOneBits" "countTrailingZeros"
    "cross" "degrees" "determinant" "distance" "dot" "exp" "exp2"
    "extractBits" "faceForward" "firstLeadingBit" "firstTrailingBit"
    "floor" "fma" "fract" "frexp" "insertBits" "inverseSqrt" "ldexp"
    "length" "log" "log2" "max" "min" "mix" "modf" "normalize" "pow"
    "quantizeToF16" "radians" "reflect" "refract" "reverseBits" "round"
    "saturate" "sign" "sin" "sinh" "smoothstep" "sqrt" "step" "tan" "tanh"
    "transpose" "trunc"
    ;; Derivative built-in functions
    "dpdx" "dpdxCoarse" "dpdxFine" "dpdy" "dpdyCoarse" "dpdyFine" "fwidth"
    "fwidthCoarse" "fwidthFine"
    ;; Texture built-in functions
    "textureDimensions" "textureGather" "textureGatherCompare" "textureLoad"
    "textureNumLayers" "textureNumLevels" "textureNumSamples" "textureSample"
    "textureSampleBias" "textureSampleCompare" "textureSampleCompareLevel"
    "textureSampleGrad" "textureSampleLevel" "textureSampleBaseClampToEdge"
    "textureStore"
    ;; Data packing built-in functions
    "pack4x8snorm" "pack4x8unorm" "pack2x16snorm" "pack2x16unorm"
    "pack2x16float"
    ;; Data unpacking built-in functions
    "unpack4x8snorm" "unpack4x8unorm" "unpack2x16snorm" "unpack2x16unorm"
    "unpack2x16float"
    ;; Synchronization built-in functions
    "storageBarrier" "textureBarrier" "workgroupBarrier" "workgroupUniformLoad"
    ;; Built-in inputs and outputs
    "frag_depth" "front_facing" "global_invocation_id" "instance_index"
    "local_invocation_id" "local_invocation_index" "num_workgroups"
    "position" "sample_index" "sample_mask" "vertex_index" "workgroup_id"
    )
  "WGSL built-in functions from https://www.w3.org/TR/WGSL/")

;; Note: The built-in inputs and outputs should perhaps not be lumped
;; in with the other built-in keywords. They are used in attributes,
;; but classifying them as general built-ins means that any use of
;; these identifiers receives the syntax highlighting of a built-in
;; value rather than a regular identifier.

(defvar wgsl-ts-mode--font-lock-settings
  (treesit-font-lock-rules
   :language 'wgsl
   :feature 'comment
   '([(line_comment) (block_comment)] @font-lock-comment-face)

   :language 'wgsl
   :feature 'bracket
   '((["(" ")" "[" "]" "{" "}"]) @font-lock-bracket-face)

   :language 'wgsl
   :feature 'builtin
   `((call_expression
      function: ((template_ident) @font-lock-builtin-face
		 (:match ,(rx-to-string
			   `(seq bol
				 (or ,@wgsl-ts-mode--builtins)
				 eol))
			 @font-lock-builtin-face))))

   :language 'wgsl
   :feature 'constant
   '((bool_literal) @font-lock-constant-face)

   :language 'wgsl
   :feature 'delimiter
   '((["," "." ";" ":"]) @font-lock-delimiter-face)

   :language 'wgsl
   :feature 'operator
   `(([,@wgsl-ts-mode--operators]) @font-lock-operator-face)

   :language 'wgsl
   :feature 'definition
   '((function_decl
      name: (identifier) @font-lock-function-name-face)
     (struct_decl "struct" (identifier) @font-lock-type-face)
     (type_alias_decl "alias" (identifier) @font-lock-type-face)
     (global_const_decl
      name: (identifier) @font-lock-variable-name-face)
     (global_variable_decl
      name: (identifier) @font-lock-variable-name-face)
     (variable_statement
      name: (identifier) @font-lock-variable-name-face)
     (value_statement
      name: (identifier) @font-lock-variable-name-face))

   :language 'wgsl
   :feature 'keyword
   `(([,@wgsl-ts-mode--keywords]) @font-lock-keyword-face)

   :language 'wgsl
   :feature 'attribute
   '((attribute "@" :anchor (identifier) @font-lock-preprocessor-face))
   ))

(defun wgsl-ts-mode--defun-name (node)
  "Return the defun name of NODE.
Return nil if there is no name or if NODE is not a defun node."
  (pcase (treesit-node-type node)
    ("function_decl"
     (treesit-node-text
      (treesit-node-child-by-field-name node "name") t))
    ("struct_decl"
     (treesit-node-text
      (treesit-node-child node 1) t))))

;;;###autoload
(define-derived-mode wgsl-ts-mode prog-mode "WGSL[ts]"
  "Major mode for editing WGSL with tree-sitter."
  :syntax-table wgsl-ts-mode--syntax-table
  (when (treesit-ready-p 'wgsl)
    (treesit-parser-create 'wgsl)

    ;; Comments.
    (setq-local comment-start "// ")
    (setq-local comment-end "")
    (setq-local comment-start-skip (rx "//" (* (syntax whitespace))))

    ;; Navigation
    (setq-local treesit-defun-type-regexp
		(regexp-opt '("function_decl"
			      "struct_decl")))
    (setq-local treesit-defun-name-function #'wgsl-ts-mode--defun-name)

    ;; Imenu.
    (setq-local treesit-simple-imenu-settings
		`(("Fn" "\\`function_decl\\'" nil nil)
		  ("St" "\\`struct_decl\\'" nil nil)))

    ;; Indent.
    (setq-local indent-tabs-mode t
		treesit-simple-indent-rules wgsl-ts-mode--indent-rules)

    ;; Font-lock.
    (setq-local treesit-font-lock-settings wgsl-ts-mode--font-lock-settings)
    (setq-local treesit-font-lock-feature-list
		'((comment definition)
		  (keyword attribute)
		  (builtin constant)
		  (bracket delimiter operator)))

    (treesit-major-mode-setup)))

(if (treesit-ready-p 'wgsl)
    (add-to-list 'auto-mode-alist '("\\.wgsl\\'" . wgsl-ts-mode)))

(provide 'wgsl-ts-mode)

;;; wgsl-ts-mode.el ends here
