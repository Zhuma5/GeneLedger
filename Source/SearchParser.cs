using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using RimWorld;
using Verse;

namespace GeneLedger
{
    /// <summary>
    /// Parses and evaluates the Gene Ledger's advanced search syntax.
    /// Supports: plain text, category:[name], mod:[name], xeno:[name],
    ///           c:&lt;=3, m:>2, a:1, and boolean &amp; | ! operators.
    /// </summary>
    public static class SearchParser
    {
        // ──── Token ────────────────────────────────────────────────────────

        private class Token
        {
            public readonly string Type;
            public readonly string Value;
            public Token(string type, string value) { Type = type; Value = value; }
        }

        // ──── Public API ───────────────────────────────────────────────────

        public static bool Matches(GeneDef gene, string rawQuery)
        {
            if (rawQuery.NullOrEmpty()) return true;
            try
            {
                var tokens = Tokenize(rawQuery.Trim());
                int index = 0;
                return EvalOr(tokens, ref index, gene);
            }
            catch
            {
                return gene.label.IndexOf(rawQuery, StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }

        // ──── Tokenizer ────────────────────────────────────────────────────

        private static List<Token> Tokenize(string input)
        {
            var tokens = new List<Token>();
            int i = 0;
            while (i < input.Length)
            {
                char c = input[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (c == '&') { tokens.Add(new Token("AND", "&")); i++; continue; }
                if (c == '|') { tokens.Add(new Token("OR", "|")); i++; continue; }
                if (c == '!') { tokens.Add(new Token("NOT", "!")); i++; continue; }
                if (c == '(') { tokens.Add(new Token("LP", "(")); i++; continue; }
                if (c == ')') { tokens.Add(new Token("RP", ")")); i++; continue; }

                int start = i;
                while (i < input.Length && !IsOperatorChar(input[i])) i++;
                string term = input.Substring(start, i - start).Trim();
                if (term.Length > 0) tokens.Add(new Token("TERM", term));
            }
            return tokens;
        }

        private static bool IsOperatorChar(char c)
            => c == '&' || c == '|' || c == '!' || c == '(' || c == ')';

        // ──── Recursive-descent parser ─────────────────────────────────────

        private static bool EvalOr(List<Token> tokens, ref int i, GeneDef gene)
        {
            bool left = EvalAnd(tokens, ref i, gene);
            while (i < tokens.Count && tokens[i].Type == "OR")
            {
                i++;
                bool right = EvalAnd(tokens, ref i, gene);
                left = left || right;
            }
            return left;
        }

        private static bool EvalAnd(List<Token> tokens, ref int i, GeneDef gene)
        {
            bool left = EvalNot(tokens, ref i, gene);
            while (i < tokens.Count && tokens[i].Type == "AND")
            {
                i++;
                bool right = EvalNot(tokens, ref i, gene);
                left = left && right;
            }
            return left;
        }

        private static bool EvalNot(List<Token> tokens, ref int i, GeneDef gene)
        {
            if (i < tokens.Count && tokens[i].Type == "NOT")
            {
                i++;
                return !EvalAtom(tokens, ref i, gene);
            }
            return EvalAtom(tokens, ref i, gene);
        }

        private static bool EvalAtom(List<Token> tokens, ref int i, GeneDef gene)
        {
            if (i >= tokens.Count) return true;

            if (tokens[i].Type == "LP")
            {
                i++;
                bool val = EvalOr(tokens, ref i, gene);
                if (i < tokens.Count && tokens[i].Type == "RP") i++;
                return val;
            }

            if (tokens[i].Type == "TERM")
            {
                string term = tokens[i].Value;
                i++;
                return EvalTerm(term, gene);
            }

            return true;
        }

        // ──── Term evaluation ──────────────────────────────────────────────

        private static bool EvalTerm(string term, GeneDef gene)
        {
            // category:[name]
            if (term.StartsWith("category:", StringComparison.OrdinalIgnoreCase))
            {
                string val = term.Substring(9).Trim();
                string cat = gene.displayCategory != null ? gene.displayCategory.label : "other";
                return cat.IndexOf(val, StringComparison.OrdinalIgnoreCase) >= 0;
            }

            // mod:[name]
            if (term.StartsWith("mod:", StringComparison.OrdinalIgnoreCase))
            {
                string modFilter = term.Substring(4).Trim();
                string modName = gene.modContentPack != null ? gene.modContentPack.Name : "vanilla";
                return modName.IndexOf(modFilter, StringComparison.OrdinalIgnoreCase) >= 0;
            }

            // xeno:[name]
            if (term.StartsWith("xeno:", StringComparison.OrdinalIgnoreCase))
            {
                string xenoFilter = term.Substring(5).Trim();
                foreach (XenotypeDef x in DefDatabase<XenotypeDef>.AllDefs)
                {
                    if (x.label.IndexOf(xenoFilter, StringComparison.OrdinalIgnoreCase) >= 0
                        && x.genes != null && x.genes.Contains(gene))
                        return true;
                }
                return false;
            }

            // Quantitative: c:<=n  m:>n  a:n
            var match = Regex.Match(term, @"^([cma]):?\s*([><=!]{1,2})?\s*(-?\d+)$", RegexOptions.IgnoreCase);
            if (match.Success)
            {
                char metric = char.ToLower(match.Groups[1].Value[0]);
                string op = match.Groups[2].Value;
                if (string.IsNullOrEmpty(op)) op = "==";
                if (!int.TryParse(match.Groups[3].Value, out int target)) return true;

                int value;
                if (metric == 'c') value = gene.biostatCpx;
                else if (metric == 'm') value = gene.biostatMet;
                else if (metric == 'a') value = gene.biostatArc;
                else value = 0;

                return EvalOp(value, op, target);
            }

            // Plain text
            string label = gene.label ?? gene.defName;
            string catLabel = gene.displayCategory != null ? gene.displayCategory.label : string.Empty;
            return label.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                || gene.defName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                || catLabel.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool EvalOp(int value, string op, int target)
        {
            switch (op)
            {
                case ">": return value > target;
                case ">=": return value >= target;
                case "<": return value < target;
                case "<=": return value <= target;
                case "=":
                case "==": return value == target;
                case "!=": return value != target;
                default: return true;
            }
        }
    }
}
