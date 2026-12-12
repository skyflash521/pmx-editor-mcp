using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace PmxEditorMcp
{
    /// <summary>
    /// AutoLuminousSetter 1.1 の数式の計算器。
    /// </summary>
    public sealed class FormulaCalculator
    {
        private static readonly StringComparer Names = StringComparer.InvariantCultureIgnoreCase;

        private static readonly Random Randoms = new Random();

        private static readonly Operator[] Singles =
        {
            new Operator("!") { Int1 = x => x == 0 ? 1 : 0, Real1 = x => x == 0.0 ? 1 : 0 },
            new Operator("-") { Int1 = x => -x, Real1 = x => -x },
            new Operator("~") { Int1 = x => ~x },
        };

        private static readonly Operator[] Duals =
        {
            new Operator("*", 2) { Int2 = (x, y) => x * y, Real2 = (x, y) => x * y },
            new Operator("/", 2) { Int2 = (x, y) => x / y, Real2 = (x, y) => x / y },
            new Operator("%", 2) { Int2 = (x, y) => x % y, Real2 = (x, y) => x % y },
            new Operator("+", 3) { Int2 = (x, y) => x + y, Real2 = (x, y) => x + y },
            new Operator("-", 3) { Int2 = (x, y) => x - y, Real2 = (x, y) => x - y },
            new Operator("<<", 4) { Int2 = (x, y) => x << y },
            new Operator(">>", 4) { Int2 = (x, y) => x >> y },
            new Operator("<", 5) { Compare = (x, y) => x < y ? 1 : 0 },
            new Operator("<=", 5) { Compare = (x, y) => x <= y ? 1 : 0 },
            new Operator(">", 5) { Compare = (x, y) => x > y ? 1 : 0 },
            new Operator(">=", 5) { Compare = (x, y) => x >= y ? 1 : 0 },
            new Operator("==", 6) { Compare = (x, y) => x == y ? 1 : 0 },
            new Operator("!=", 6) { Compare = (x, y) => x != y ? 1 : 0 },
            new Operator("&", 7) { Int2 = (x, y) => x & y },
            new Operator("And", 7) { Int2 = (x, y) => x & y },
            new Operator("^", 8) { Int2 = (x, y) => x ^ y },
            new Operator("Xor", 8) { Int2 = (x, y) => x ^ y },
            new Operator("|", 9) { Int2 = (x, y) => x | y },
            new Operator("Or", 9) { Int2 = (x, y) => x | y },
            new Operator("&&", 10)
            {
                Int2 = (x, y) => x != 0 && y != 0 ? 1 : 0,
                Real2 = (x, y) => x != 0.0 && y != 0.0 ? 1 : 0,
            },
            new Operator("||", 11)
            {
                Int2 = (x, y) => x != 0 || y != 0 ? 1 : 0,
                Real2 = (x, y) => x != 0.0 || y != 0.0 ? 1 : 0,
            },
        };

        private static readonly Operator[] Functions =
        {
            new Operator("abs") { Int1 = Math.Abs, Real1 = Math.Abs },
            new Operator("sin") { Real1 = Math.Sin },
            new Operator("cos") { Real1 = Math.Cos },
            new Operator("tan") { Real1 = Math.Tan },
            new Operator("acos") { Real1 = Math.Acos },
            new Operator("asin") { Real1 = Math.Asin },
            new Operator("atan") { Real1 = Math.Atan },
            new Operator("atan2") { Real2 = Math.Atan2 },
            new Operator("atan2s") { Real2 = (x, y) => (Math.Atan2(x, y) / Math.PI + 1.0) / 2.0 },
            new Operator("sinh") { Real1 = Math.Sinh },
            new Operator("cosh") { Real1 = Math.Cosh },
            new Operator("tanh") { Real1 = Math.Tanh },
            new Operator("round") { Real1 = Math.Round },
            new Operator("trunc") { Real1 = Math.Truncate },
            new Operator("ceiling") { Real1 = Math.Ceiling },
            new Operator("floor") { Real1 = Math.Floor },
            new Operator("frac") { Real1 = x => x - Math.Floor(x) },
            new Operator("exp") { Real1 = Math.Exp },
            new Operator("exp2") { Real1 = x => Math.Pow(2.0, x) },
            new Operator("ln") { Real1 = Math.Log },
            new Operator("log") { Real1 = Math.Log10 },
            new Operator("log2") { Real1 = x => Math.Log(x, 2.0) },
            new Operator("logv") { Real2 = Math.Log },
            new Operator("pow") { Real2 = Math.Pow },
            new Operator("sign") { Int1 = x => Math.Sign(x), Real1 = x => Math.Sign(x) },
            new Operator("sqrt") { Real1 = Math.Sqrt },
            new Operator("max") { Real2 = (x, y) => !(x > y) ? y : x },
            new Operator("min") { Real2 = (x, y) => !(x < y) ? y : x },
            new Operator("rnd") { Real0 = () => Randoms.NextDouble() },
            new Operator("pi") { Real0 = () => Math.PI },
            new Operator("saturate") { Real1 = x => !(x < 0.0) ? (!(x > 1.0) ? x : 1.0) : 0.0 },
            new Operator("length")
            {
                Real1 = Math.Abs,
                Real2 = (x, y) => Math.Sqrt(x * x + y * y),
                Real3 = (x, y, z) => Math.Sqrt(x * x + y * y + z * z),
            },
            new Operator("lerp") { Real3 = (x, y, z) => x + z * (y - x) },
            new Operator("int") { Truncate = x => (int)x },
        };

        private static readonly Dictionary<string, Operator> SingleNames =
            Singles.ToDictionary(one => one.Script, Names);

        private static readonly Dictionary<string, Operator> DualNames =
            Duals.ToDictionary(one => one.Script, Names);

        private static readonly Dictionary<string, Operator> FunctionNames =
            Functions.ToDictionary(one => one.Script, Names);

        private static readonly uint MostPriority = Duals.Max(one => one.Priority);

        private readonly double? _number;

        private readonly List<Token> _tokens;

        private FormulaCalculator(double? number, List<Token> tokens)
        {
            _number = number;
            _tokens = tokens;
        }

        /// <summary>
        /// 字句を読めなければ偽で、理由を渡す。
        /// </summary>
        public static bool TryRead(string text, out FormulaCalculator formula, out string message)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            formula = null;
            message = null;
            double number;
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
            {
                formula = new FormulaCalculator(number, null);

                return true;
            }

            try
            {
                formula = new FormulaCalculator(null, Lex(text));

                return true;
            }
            catch (FormulaException failed)
            {
                message = failed.Message;

                return false;
            }
        }

        /// <summary>
        /// 計算できなければ偽で、理由を渡す。
        /// </summary>
        public bool TryEvaluate(IDictionary<string, double> variables, out double value, out string message)
        {
            if (variables == null)
            {
                throw new ArgumentNullException(nameof(variables));
            }

            message = null;
            if (_number.HasValue)
            {
                value = _number.Value;

                return true;
            }

            value = 0.0;
            try
            {
                Dictionary<string, double> named = new Dictionary<string, double>(variables, Names);
                List<Token> tokens = _tokens.Select(token => token.Copy()).ToList();
                Bind(tokens);
                foreach (Token token in tokens.Where(token => token.Type == TokenType.Ident))
                {
                    double given;
                    if (named.TryGetValue(token.Text, out given))
                    {
                        token.Real = given;
                        token.Type = TokenType.Real;
                    }
                }

                Token unknown = tokens.FirstOrDefault(token => token.Type == TokenType.Ident);
                if (unknown != null)
                {
                    throw new FormulaException("名前 " + unknown.Text + " を知らない。");
                }

                Token result = Simple(Full(tokens));
                value = result.Type == TokenType.Int ? result.Int : result.Real;

                return true;
            }
            catch (FormulaException failed)
            {
                message = failed.Message;
            }
            catch (DivideByZeroException)
            {
                message = "整数を0で割っている。";
            }
            catch (OverflowException)
            {
                message = "整数の計算があふれた。";
            }
            catch (ArithmeticException)
            {
                message = "計算できない値を関数へ渡している。";
            }

            return false;
        }

        private static List<Token> Lex(string expression)
        {
            List<Token> list = new List<Token> { new Token(TokenType.Disable) };
            StringBuilder held = new StringBuilder();
            TokenType current = TokenType.Unknown;
            bool exponent = false;
            foreach (char c in expression + " ")
            {
                TokenType next = current;
                bool alone = false;
                if (current == TokenType.Text)
                {
                    if (c == '"')
                    {
                        next = TokenType.Unknown;
                    }
                }
                else
                {
                    if (c == 'E' || c == 'e')
                    {
                        if (current == TokenType.Real)
                        {
                            exponent = true;
                        }
                    }
                    else if (c != '+' && c != '-')
                    {
                        exponent = false;
                    }

                    if (('0' <= c && c <= '9') || exponent || c == '.')
                    {
                        if (current != TokenType.Ident)
                        {
                            next = TokenType.Real;
                        }
                    }
                    else if (('a' <= c && c <= 'z') || ('A' <= c && c <= 'Z') || c == '_')
                    {
                        next = TokenType.Ident;
                    }
                    else
                    {
                        switch (c)
                        {
                            case '\t':
                            case '\n':
                            case '\r':
                            case ' ':
                                next = TokenType.Disable;
                                break;
                            case '(':
                                next = TokenType.Open;
                                alone = true;
                                break;
                            case ',':
                                next = TokenType.Comma;
                                alone = true;
                                break;
                            case ')':
                                next = TokenType.Close;
                                alone = true;
                                break;
                            case '"':
                                next = TokenType.Text;
                                break;
                            default:
                                next = TokenType.Operand;
                                break;
                        }
                    }
                }

                if (current != next || alone)
                {
                    Flush(list, current, held.ToString());
                    held.Clear();
                    current = next;
                }

                held.Append(c);
            }

            return list.Where(token => token.Type != TokenType.Disable).ToList();
        }

        private static void Flush(List<Token> list, TokenType type, string text)
        {
            switch (type)
            {
                case TokenType.Real:
                    list.Add(Number(text));
                    break;

                case TokenType.Text:
                    list.Add(new Token(TokenType.Text)
                    {
                        Text = text.Length < 2 ? string.Empty : text.Substring(1, text.Length - 2),
                    });
                    break;

                case TokenType.Ident:
                    list.Add(new Token(TokenType.Ident) { Text = text });
                    break;

                case TokenType.Operand:
                    string script = text;
                    if (!DualNames.ContainsKey(script))
                    {
                        Operator suffix = Singles.FirstOrDefault(one => script.Length > one.Script.Length
                            && Names.Compare(script.Substring(script.Length - one.Script.Length), one.Script) == 0);
                        if (suffix != null)
                        {
                            list.Add(new Token(TokenType.Operand)
                            {
                                Text = script.Substring(0, script.Length - suffix.Script.Length),
                            });
                            script = suffix.Script;
                        }
                    }

                    list.Add(new Token(TokenType.Operand) { Text = script });
                    break;

                case TokenType.Open:
                    if (list[list.Count - 1].Type == TokenType.Ident)
                    {
                        list[list.Count - 1].Type = TokenType.Function;
                    }

                    list.Add(new Token(TokenType.Open));
                    break;

                case TokenType.Close:
                case TokenType.Comma:
                case TokenType.Disable:
                    list.Add(new Token(type));
                    break;
            }
        }

        private static Token Number(string text)
        {
            if (text.IndexOf('.') < 0 && text.IndexOf('e') < 0 && text.IndexOf('E') < 0)
            {
                int whole;
                if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out whole))
                {
                    throw new FormulaException("整数 " + text + " を読めない。");
                }

                return new Token(TokenType.Int) { Int = whole };
            }

            double real;
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out real))
            {
                throw new FormulaException("数 " + text + " を読めない。");
            }

            return new Token(TokenType.Real) { Real = real };
        }

        private static void Bind(List<Token> tokens)
        {
            foreach (Token token in tokens.Where(token => token.Type == TokenType.Ident))
            {
                if (SingleNames.ContainsKey(token.Text) || DualNames.ContainsKey(token.Text))
                {
                    token.Type = TokenType.Operand;
                }
            }

            for (int at = 0; at < tokens.Count; at++)
            {
                Token token = tokens[at];
                if (token.Type == TokenType.Operand)
                {
                    if (at == tokens.Count - 1)
                    {
                        throw Syntax();
                    }

                    bool single = true;
                    if (at > 0)
                    {
                        Token before = tokens[at - 1];
                        Token after = tokens[at + 1];
                        if (!IsValue(after.Type) && after.Type != TokenType.Open && !SingleNames.ContainsKey(after.Text))
                        {
                            throw Syntax();
                        }

                        single = !IsValue(before.Type) && before.Type != TokenType.Close;
                    }

                    Operator found;
                    if (!(single ? SingleNames : DualNames).TryGetValue(token.Text, out found))
                    {
                        throw new FormulaException("演算子 " + token.Text + " を知らない。");
                    }

                    token.Operator = found;
                }
                else if (token.Type == TokenType.Function)
                {
                    Operator found;
                    if (!FunctionNames.TryGetValue(token.Text, out found))
                    {
                        throw new FormulaException("関数 " + token.Text + " を知らない。");
                    }

                    token.Operator = found;
                }
            }
        }

        private static bool IsValue(TokenType type)
        {
            return type == TokenType.Real || type == TokenType.Int || type == TokenType.Function
                || type == TokenType.Ident || type == TokenType.Text;
        }

        private static List<Token> Full(List<Token> tokens)
        {
            List<Token> list = new List<Token>(tokens);
            while (true)
            {
                int open = -1;
                int close = -1;
                for (int at = 0; at < list.Count; at++)
                {
                    if (list[at].Type == TokenType.Open)
                    {
                        open = at;
                    }
                    else if (list[at].Type == TokenType.Close)
                    {
                        if (open < 0)
                        {
                            throw Syntax();
                        }

                        close = at;
                        break;
                    }
                }

                if (close < 0)
                {
                    if (open >= 0)
                    {
                        throw Syntax();
                    }

                    return list;
                }

                List<Token> parts = Split(list.GetRange(open + 1, close - open - 1));
                if (open > 0 && list[open - 1].Type == TokenType.Function)
                {
                    Token called = Call(list[open - 1], parts);
                    list.RemoveRange(open - 1, close - open + 2);
                    list.Insert(open - 1, called);
                }
                else
                {
                    if (parts.Count == 0)
                    {
                        throw Syntax();
                    }

                    list.RemoveRange(open, close - open + 1);
                    list.Insert(open, parts[0]);
                }
            }
        }

        private static List<Token> Split(List<Token> tokens)
        {
            List<Token> parts = new List<Token>();
            if (tokens.Count == 0)
            {
                return parts;
            }

            int start = 0;
            for (int at = 0; at < tokens.Count; at++)
            {
                if (tokens[at].Type == TokenType.Comma)
                {
                    parts.Add(Simple(tokens.GetRange(start, at - start)));
                    start = at + 1;
                }
            }

            parts.Add(Simple(tokens.GetRange(start, tokens.Count - start)));

            return parts;
        }

        private static Token Call(Token function, List<Token> parts)
        {
            Operator called = function.Operator;
            int count = parts.Count;
            int[] ints = new int[8];
            double[] reals = new double[8];
            bool whole = true;
            for (int at = 0; at < count && at < 8; at++)
            {
                if (parts[at].Type == TokenType.Int)
                {
                    ints[at] = parts[at].Int;
                    reals[at] = parts[at].Int;
                }
                else if (parts[at].Type == TokenType.Real)
                {
                    whole = false;
                    reals[at] = parts[at].Real;
                }
            }

            if (called.Int1 != null && whole && count == 1)
            {
                return new Token(TokenType.Int) { Int = called.Int1(ints[0]) };
            }

            if (called.Real3 != null && count == 3)
            {
                return new Token(TokenType.Real) { Real = called.Real3(reals[0], reals[1], reals[2]) };
            }

            if (called.Real2 != null && count == 2)
            {
                return new Token(TokenType.Real) { Real = called.Real2(reals[0], reals[1]) };
            }

            if (called.Real1 != null && count == 1)
            {
                return new Token(TokenType.Real) { Real = called.Real1(reals[0]) };
            }

            if (called.Truncate != null && count == 1)
            {
                return new Token(TokenType.Int) { Int = called.Truncate(reals[0]) };
            }

            if (called.Real0 != null && count == 0)
            {
                return new Token(TokenType.Real) { Real = called.Real0() };
            }

            throw new FormulaException("関数 " + function.Text + " に渡した引数の数が合わない。");
        }

        private static Token Simple(List<Token> tokens)
        {
            if (tokens.Count == 0)
            {
                throw Syntax();
            }

            List<Token> list = new List<Token>(tokens);
            for (uint priority = 0; priority <= MostPriority && list.Count > 1; priority++)
            {
                int at;
                while ((at = list.FindIndex(token => token.Type == TokenType.Operand
                    && token.Operator.Priority == priority)) >= 0)
                {
                    Reduce(list, at);
                }
            }

            if (list.Count != 1 || (list[0].Type != TokenType.Int && list[0].Type != TokenType.Real))
            {
                throw Syntax();
            }

            return list[0];
        }

        private static void Reduce(List<Token> list, int at)
        {
            Operator applied = list[at].Operator;
            Token before = at > 0 ? list[at - 1] : null;
            Token after = at < list.Count - 1 ? list[at + 1] : null;
            bool intBefore = before != null && before.Type == TokenType.Int;
            bool intAfter = after != null && after.Type == TokenType.Int;
            bool realBefore = intBefore || (before != null && before.Type == TokenType.Real);
            bool realAfter = intAfter || (after != null && after.Type == TokenType.Real);
            double left = before == null ? 0.0 : before.Type == TokenType.Int ? before.Int : before.Real;
            double right = after == null ? 0.0 : after.Type == TokenType.Int ? after.Int : after.Real;
            Token made;
            int from;
            if (applied.Int1 != null && intAfter)
            {
                made = new Token(TokenType.Int) { Int = applied.Int1(after.Int) };
                from = at;
            }
            else if (applied.Real1 != null && realAfter)
            {
                made = new Token(TokenType.Real) { Real = applied.Real1(right) };
                from = at;
            }
            else if (applied.Int2 != null && intBefore && intAfter)
            {
                made = new Token(TokenType.Int) { Int = applied.Int2(before.Int, after.Int) };
                from = at - 1;
            }
            else if (applied.Real2 != null && realBefore && realAfter)
            {
                made = new Token(TokenType.Real) { Real = applied.Real2(left, right) };
                from = at - 1;
            }
            else if (applied.Compare != null && realBefore && realAfter)
            {
                made = new Token(TokenType.Int) { Int = applied.Compare(left, right) };
                from = at - 1;
            }
            else
            {
                throw Syntax();
            }

            list.RemoveRange(from, at + 2 - from);
            list.Insert(from, made);
        }

        private static FormulaException Syntax()
        {
            return new FormulaException("数式の形が正しくない。");
        }

        private enum TokenType
        {
            Disable,
            Unknown,
            Int,
            Real,
            Text,
            Operand,
            Ident,
            Function,
            Comma,
            Open,
            Close,
        }

        private sealed class Token
        {
            public Token(TokenType type)
            {
                Type = type;
            }

            public TokenType Type { get; set; }

            public int Int { get; set; }

            public double Real { get; set; }

            public string Text { get; set; } = string.Empty;

            public Operator Operator { get; set; }

            public Token Copy()
            {
                return new Token(Type) { Int = Int, Real = Real, Text = Text, Operator = Operator };
            }
        }

        private sealed class Operator
        {
            public Operator(string script, uint priority = 0)
            {
                Script = script;
                Priority = priority;
            }

            public string Script { get; }

            public uint Priority { get; }

            public Func<int, int> Int1 { get; set; }

            public Func<int, int, int> Int2 { get; set; }

            public Func<double> Real0 { get; set; }

            public Func<double, double> Real1 { get; set; }

            public Func<double, double, double> Real2 { get; set; }

            public Func<double, double, double, double> Real3 { get; set; }

            public Func<double, double, int> Compare { get; set; }

            public Func<double, int> Truncate { get; set; }
        }

        private sealed class FormulaException : Exception
        {
            public FormulaException(string message)
                : base(message)
            {
            }
        }
    }
}
