using EveryInvoice.Differential;

if (args.Length == 0)
{
    Console.WriteLine("""
        Compares the XPath and Schematron engine with Saxon. compare.sh and xpath.sh are complete runs.
          collect <out dir> <dir or file>...              takes the invoices out of test files, one folder per kind
          mutate <in dir> <out dir> <count> <seed>        writes broken variants of them
          compare <rules.sch> <oracle.jsonl> [max shown]  runs the engine and lists every difference
          xpath-generate <out.jsonl> <count> <seed>
          xpath-compare <in.jsonl> <oracle.jsonl> [max shown]
          eval <file.xml> <expression>
          bench <rules.sch>[,<rules.sch>] <file.xml>...
          once <rules.sch>[,<rules.sch>] <file.xml>
        """);
    return 2;
}

int show = args.Length > 3 && int.TryParse(args[3], out int n) ? n : 20;
switch (args[0])
{
    case "collect": Corpus.Collect(args[1], args.Skip(2)); return 0;
    case "mutate": Mutator.Run(args[1], args[2], int.Parse(args[3]), int.Parse(args[4])); return 0;
    case "compare": return SchematronComparison.Run(args[1], args[2], show);
    case "xpath-generate": ExpressionGenerator.Run(args[1], int.Parse(args[2]), int.Parse(args[3])); return 0;
    case "xpath-compare": return ExpressionComparison.Run(args[1], args[2], show);
    case "eval": Console.WriteLine(ExpressionComparison.Evaluate(File.ReadAllText(args[1]), args[2])); return 0;
    case "once": Bench.Once(args[1].Split(','), args[2]); return 0;
    case "bench": Bench.Run(args[1].Split(','), args.Skip(2).ToArray()); return 0;
    default: Console.Error.WriteLine("Unknown command " + args[0]); return 2;
}
