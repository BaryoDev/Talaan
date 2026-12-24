import de.kosit.validationtool.api.*;
import de.kosit.validationtool.impl.DefaultCheck;
import de.kosit.validationtool.impl.xml.ProcessorProvider;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.util.*;
import java.util.concurrent.*;
import javax.xml.transform.stream.StreamSource;
import net.sf.saxon.s9api.*;

/**
 * Runs an official checker over many files in one JVM and writes the same JSON lines as
 * "everyinvoice validate --batch".
 *
 * kosit   Oracle kosit &lt;configuration dir&gt; &lt;list&gt; &lt;out.jsonl&gt; [threads]
 *         The official KoSIT validator. Severities are those after the scenario's customLevel.
 * xslt    Oracle xslt &lt;a.xsl[,b.xsl...]&gt; &lt;list&gt; &lt;out.jsonl&gt; [threads]
 *         Compiled Schematron files only, each run with Saxon. No XSD and no scenarios.
 *         Severities are the Schematron's own.
 * set     Oracle set &lt;rules dir&gt;,&lt;rule-sets.tsv&gt;,&lt;name&gt; &lt;list&gt; &lt;out.jsonl&gt; [threads]
 *         XSD and compiled Schematron files chosen by root element and profile id, as listed in
 *         rule-sets.tsv. The Schematron files run even when the XSD check fails.
 * values  Oracle values &lt;values.xsd&gt; &lt;in.tsv&gt; &lt;out.tsv&gt;
 *         Checks single values with the XML parser the KoSIT validator uses. Each input line is
 *         an element name, a tab and the text in base64; the output adds a tab and 1 or 0.
 */
public class Oracle {
    static final String REP = "http://www.xoev.de/de/validator/varl/1";
    static final String SCN = "http://www.xoev.de/de/validator/framework/1/scenarios";
    static final String SVRL = "http://purl.oclc.org/dsdl/svrl";

    interface Runner { String run(String file) throws Exception; }

    public static void main(String[] args) throws Exception {
        String mode = args[0];
        if (mode.equals("values")) { values(args[1], args[2], args[3]); return; }
        List<String> files = new ArrayList<>();
        for (String l : Files.readAllLines(Paths.get(args[2]))) if (!l.isBlank()) files.add(l.trim());
        int threads = args.length > 4 ? Integer.parseInt(args[4]) : 2;
        Runner runner = mode.equals("kosit") ? kosit(Paths.get(args[1])) : mode.equals("set") ? set(args[1].split(",")) : xslt(args[1].split(","));

        long start = System.currentTimeMillis();
        ExecutorService pool = Executors.newFixedThreadPool(threads);
        // An OutputStreamWriter replaces half of a surrogate pair, which Saxon can leave when it cuts a
        // long value in an error text. Files.newBufferedWriter would throw.
        try (BufferedWriter out = new BufferedWriter(new OutputStreamWriter(new FileOutputStream(args[3]), StandardCharsets.UTF_8))) {
            ArrayDeque<Future<String>> pending = new ArrayDeque<>();
            for (String f : files) {
                pending.add(pool.submit(() -> {
                    try {
                        return runner.run(f);
                    } catch (Throwable t) {
                        return "{\"file\":" + q(f) + ",\"valid\":false,\"scenario\":null,\"schemaValid\":false,\"findings\":[],\"error\":" + q(t.toString()) + "}";
                    }
                }));
                if (pending.size() > threads * 8) { out.write(pending.poll().get()); out.write("\n"); }
            }
            while (!pending.isEmpty()) { out.write(pending.poll().get()); out.write("\n"); }
        } finally {
            pool.shutdownNow();
        }
        System.err.println(files.size() + " files, " + (System.currentTimeMillis() - start) + " ms");
    }

    static void values(String schema, String in, String out) throws Exception {
        javax.xml.validation.Validator validator = javax.xml.validation.SchemaFactory
            .newInstance("http://www.w3.org/2001/XMLSchema").newSchema(new File(schema)).newValidator();
        try (BufferedWriter w = Files.newBufferedWriter(Paths.get(out), StandardCharsets.UTF_8)) {
            for (String line : Files.readAllLines(Paths.get(in))) {
                String[] parts = line.split("\t", -1);
                String text = new String(Base64.getDecoder().decode(parts[1]), StandardCharsets.UTF_8)
                    .replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;").replace("\r", "&#13;");
                int valid = 1;
                try {
                    validator.validate(new StreamSource(new StringReader("<" + parts[0] + ">" + text + "</" + parts[0] + ">")));
                } catch (org.xml.sax.SAXParseException e) {
                    if (!e.getMessage().startsWith("cvc-")) throw e;
                    valid = 0;
                } catch (ArrayIndexOutOfBoundsException e) {
                    // The parser stumbles over base64 with characters beyond ASCII: not valid either.
                    valid = 0;
                }
                w.write(line + "\t" + valid + "\n");
            }
        }
    }

    static Runner kosit(Path dir) throws Exception {
        Processor processor = ProcessorProvider.getProcessor();
        Configuration config = Configuration.load(dir.resolve("scenarios.xml").toUri(), dir.toUri()).build(processor);
        DefaultCheck check = new DefaultCheck(processor, config);
        XPathCompiler xpath = processor.newXPathCompiler();
        xpath.declareNamespace("rep", REP);
        xpath.declareNamespace("s", SCN);
        XPathExecutable steps = xpath.compile("//rep:validationStepResult/rep:message");
        XPathExecutable custom = xpath.compile("//s:customLevel");
        XPathExecutable name = xpath.compile("string((//rep:scenarioMatched/s:scenario/s:name)[1])");
        return file -> {
            Result r = check.checkInput(InputFactory.read(Paths.get(file)));
            XdmNode report = r.getReport();
            Map<String, String> levels = new HashMap<>();
            StringBuilder findings = new StringBuilder();
            String scenario = "";
            if (report != null) {
                for (XdmItem i : eval(custom, report))
                    for (String code : i.getStringValue().trim().split("\\s+"))
                        levels.put(code, ((XdmNode) i).getAttributeValue(new QName("level")));
                scenario = eval(name, report).itemAt(0).getStringValue();
                for (XdmItem i : eval(steps, report)) {
                    XdmNode m = (XdmNode) i;
                    String code = m.getAttributeValue(new QName("code"));
                    String level = levels.getOrDefault(code, m.getAttributeValue(new QName("level")));
                    String at = m.getAttributeValue(new QName("xpathLocation"));
                    if (at == null) at = "line " + m.getAttributeValue(new QName("lineNumber"));
                    add(findings, code, level, at, m.getStringValue());
                }
            }
            String error = r.isWellformed() ? String.join("; ", r.getProcessingErrors()) : "not well-formed: " + String.join("; ", r.getProcessingErrors());
            return "{\"file\":" + q(file) + ",\"valid\":" + r.isAcceptable() + ",\"scenario\":" + (scenario.isEmpty() ? "null" : q(scenario))
                + ",\"schemaValid\":" + r.isSchemaValid() + ",\"findings\":[" + findings + "],\"error\":" + (error.isEmpty() ? "null" : q(error)) + "}";
        };
    }

    static Runner set(String[] args) throws Exception {
        Path rules = Paths.get(args[0]);
        Map<String, Runner> runners = new HashMap<>();
        Map<String, String> chosen = new HashMap<>();
        Map<String, javax.xml.validation.Schema> schemas = new HashMap<>();
        for (String line : Files.readAllLines(Paths.get(args[1]))) {
            String[] f = line.split("\t");
            if (line.startsWith("#") || !f[0].equals(args[2])) continue;
            chosen.put(f[1] + " " + f[2], f[3]);
            if (!schemas.containsKey(f[3])) {
                javax.xml.validation.SchemaFactory factory = javax.xml.validation.SchemaFactory.newInstance("http://www.w3.org/2001/XMLSchema");
                schemas.put(f[3], factory.newSchema(rules.resolve(f[3]).toFile()));
            }
            String[] sheets = f[4].split(",");
            for (int i = 0; i < sheets.length; i++) sheets[i] = rules.resolve(sheets[i]).toString();
            runners.put(f[1] + " " + f[2], xslt(sheets));
        }
        Processor processor = ProcessorProvider.getProcessor();
        XPathCompiler xpath = processor.newXPathCompiler();
        XPathExecutable rootName = xpath.compile("local-name(/*)");
        XPathExecutable profileId = xpath.compile("normalize-space((/*/*:CustomizationID, /*/*:ExchangedDocumentContext/*:GuidelineSpecifiedDocumentContextParameter/*:ID)[1])");
        return file -> {
            XdmNode doc = processor.newDocumentBuilder().build(new StreamSource(new File(file)));
            String name = eval(rootName, doc).itemAt(0).getStringValue();
            String key = name + " " + eval(profileId, doc).itemAt(0).getStringValue();
            if (!runners.containsKey(key)) key = name + " *";
            if (!runners.containsKey(key))
                return "{\"file\":" + q(file) + ",\"valid\":false,\"scenario\":null,\"schemaValid\":false,\"findings\":[],\"error\":\"no rules for this document\"}";
            boolean[] ok = { true };
            javax.xml.validation.Validator v = schemas.get(chosen.get(key)).newValidator();
            v.setErrorHandler(new org.xml.sax.ErrorHandler() {
                public void warning(org.xml.sax.SAXParseException e) { }
                public void error(org.xml.sax.SAXParseException e) { ok[0] = false; }
                public void fatalError(org.xml.sax.SAXParseException e) { ok[0] = false; }
            });
            v.validate(new StreamSource(new File(file)));
            String result = runners.get(key).run(file);
            if (!ok[0]) result = result.replaceFirst("\"valid\":true", "\"valid\":false");
            return result.replaceFirst("\"scenario\":null,\"schemaValid\":null", java.util.regex.Matcher.quoteReplacement("\"scenario\":" + q(key) + ",\"schemaValid\":" + ok[0]));
        };
    }

    static Runner xslt(String[] sheets) throws Exception {
        Processor processor = ProcessorProvider.getProcessor();
        List<XsltExecutable> compiled = new ArrayList<>();
        for (String s : sheets) compiled.add(processor.newXsltCompiler().compile(new StreamSource(new File(s))));
        XPathCompiler xpath = processor.newXPathCompiler();
        xpath.declareNamespace("svrl", SVRL);
        XPathExecutable fired = xpath.compile("/svrl:schematron-output/(svrl:failed-assert|svrl:successful-report)");
        XPathExecutable text = xpath.compile("string(svrl:text)");
        return file -> {
            StringBuilder findings = new StringBuilder();
            boolean valid = true;
            String error = null;
            XdmNode doc = processor.newDocumentBuilder().build(new StreamSource(new File(file)));
            for (XsltExecutable x : compiled) {
                XsltTransformer t = x.load();
                XdmDestination d = new XdmDestination();
                t.setInitialContextNode(doc);
                t.setDestination(d);
                t.setMessageListener((MessageListener2) (content, code, terminate, locator) -> { });
                try {
                    t.transform();
                } catch (SaxonApiException e) {
                    valid = false;
                    error = e.getMessage();
                    continue;
                }
                for (XdmItem i : eval(fired, d.getXdmNode())) {
                    XdmNode m = (XdmNode) i;
                    String flag = m.getAttributeValue(new QName("flag"));
                    String role = m.getAttributeValue(new QName("role"));
                    String level = level(flag, role);
                    if (level.equals("error") || level.equals("fatal")) valid = false;
                    add(findings, m.getAttributeValue(new QName("id")), level, m.getAttributeValue(new QName("location")), eval(text, m).itemAt(0).getStringValue());
                }
            }
            return "{\"file\":" + q(file) + ",\"valid\":" + valid + ",\"scenario\":null,\"schemaValid\":null,\"findings\":[" + findings + "],\"error\":" + (error == null ? "null" : q(error)) + "}";
        };
    }

    static String level(String flag, String role) {
        List<String> v = Arrays.asList(String.valueOf(flag), String.valueOf(role));
        if (v.contains("fatal") || v.contains("error")) return "error";
        if (v.contains("warning") || v.contains("warn")) return "warning";
        if (v.contains("information") || v.contains("info")) return "information";
        return "error";
    }

    static XdmValue eval(XPathExecutable x, XdmItem context) throws SaxonApiException {
        XPathSelector s = x.load();
        s.setContextItem(context);
        return s.evaluate();
    }

    static void add(StringBuilder b, String id, String severity, String location, String message) {
        if (b.length() > 0) b.append(',');
        b.append("{\"id\":").append(id == null ? "null" : q(id)).append(",\"severity\":").append(q(severity))
         .append(",\"location\":").append(location == null ? "null" : q(location)).append(",\"message\":").append(q(message)).append('}');
    }

    static String q(String s) {
        StringBuilder b = new StringBuilder("\"");
        for (char c : s.toCharArray()) {
            if (c == '"' || c == '\\') b.append('\\').append(c);
            else if (c < 32) b.append(String.format("\\u%04x", (int) c));
            else b.append(c);
        }
        return b.append('"').toString();
    }
}
