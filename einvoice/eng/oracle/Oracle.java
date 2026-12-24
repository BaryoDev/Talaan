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
 * "resibo validate --batch".
 *
 * kosit   Oracle kosit &lt;configuration dir&gt; &lt;list&gt; &lt;out.jsonl&gt; [threads]
 *         The official KoSIT validator. Severities are those after the scenario's customLevel.
 * xslt    Oracle xslt &lt;a.xsl[,b.xsl...]&gt; &lt;list&gt; &lt;out.jsonl&gt; [threads]
 *         Compiled Schematron files only, each run with Saxon. No XSD and no scenarios.
 *         Severities are the Schematron's own.
 */
public class Oracle {
    static final String REP = "http://www.xoev.de/de/validator/varl/1";
    static final String SCN = "http://www.xoev.de/de/validator/framework/1/scenarios";
    static final String SVRL = "http://purl.oclc.org/dsdl/svrl";

    interface Runner { String run(String file) throws Exception; }

    public static void main(String[] args) throws Exception {
        String mode = args[0];
        List<String> files = new ArrayList<>();
        for (String l : Files.readAllLines(Paths.get(args[2]))) if (!l.isBlank()) files.add(l.trim());
        int threads = args.length > 4 ? Integer.parseInt(args[4]) : 2;
        Runner runner = mode.equals("kosit") ? kosit(Paths.get(args[1])) : xslt(args[1].split(","));

        long start = System.currentTimeMillis();
        ExecutorService pool = Executors.newFixedThreadPool(threads);
        try (BufferedWriter out = Files.newBufferedWriter(Paths.get(args[3]), StandardCharsets.UTF_8)) {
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
        }
        pool.shutdown();
        System.err.println(files.size() + " files, " + (System.currentTimeMillis() - start) + " ms");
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
