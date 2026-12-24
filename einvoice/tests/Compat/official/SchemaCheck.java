import java.io.File;
import java.io.PrintWriter;
import java.nio.file.*;
import java.util.*;
import java.util.concurrent.*;
import javax.xml.XMLConstants;
import javax.xml.transform.stream.StreamSource;
import javax.xml.validation.*;
import net.sf.saxon.s9api.*;

/**
 * Checks ZUGFeRD and Factur-X files with the published schema and Schematron of their version and profile.
 * Usage: SchemaCheck &lt;documentation folder&gt; &lt;folder with the compiled 2.0 Schematron&gt; &lt;list&gt; &lt;out&gt; &lt;threads&gt;
 * The file names look like name.Version23.Comfort.CII.xml. Output: file, valid or invalid, messages; separated by tabs.
 * Files that are already in the output are skipped, so that a stopped run can go on.
 */
public class SchemaCheck {
    static final Processor SAXON = new Processor(false);
    static final Map<String, Schema> SCHEMAS = new ConcurrentHashMap<>();
    static final Map<String, XsltExecutable> RULES = new ConcurrentHashMap<>();

    public static void main(String[] args) throws Exception {
        Path result = Paths.get(args[3]);
        Set<String> done = new HashSet<>();
        if (Files.exists(result)) {
            List<String> lines = Files.readAllLines(result);
            lines.removeIf(l -> l.split("\t", -1).length != 3); // the last one can be incomplete
            Files.write(result, lines);
            lines.forEach(l -> done.add(l.substring(0, l.indexOf('\t'))));
        }
        ExecutorService pool = Executors.newFixedThreadPool(Integer.parseInt(args[4]));
        Map<String, Future<String>> results = new LinkedHashMap<>();
        for (String file : Files.readAllLines(Paths.get(args[2]))) {
            if (!done.contains(new File(file).getName())) {
                results.put(file, pool.submit(() -> check(new File(file), args[0], args[1])));
            }
        }
        try (PrintWriter out = new PrintWriter(Files.newBufferedWriter(result, StandardOpenOption.CREATE, StandardOpenOption.APPEND), true)) {
            for (Map.Entry<String, Future<String>> e : results.entrySet()) {
                String messages = e.getValue().get();
                out.println(new File(e.getKey()).getName() + "\t" + (messages.isEmpty() ? "valid" : "invalid") + "\t" + messages);
            }
        }
        pool.shutdown();
    }

    static String[] rules(String version, String profile, String documentation, String compiled) {
        if (version.equals("Version1")) {
            return new String[] { documentation + "/zugferd10/Schema/ZUGFeRD1p0.xsd", null };
        }
        if (version.equals("Version20")) {
            String[] m = switch (profile) {
                case "Minimum", "BasicWL" -> new String[] { "BASICWL und MINIMUM", "basicwl_minimum" };
                case "Extended" -> new String[] { "EXTENDED", "extended" };
                default -> new String[] { "EN16931", "en16931" };
            };
            return new String[] { documentation + "/zugferdi201/Schema/" + m[0] + "/zugferd2p0_" + m[1] + ".xsd", compiled + "/" + m[1] + ".xslt" };
        }
        String[] m = switch (profile) {
            case "Minimum" -> new String[] { "0_Factur-X_1.08_MINIMUM", "MINIMUM" };
            case "BasicWL" -> new String[] { "1_Factur-X_1.08_BASICWL", "BASIC-WL" };
            case "Basic" -> new String[] { "2_Factur-X_1.08_BASIC", "BASIC" };
            case "Extended" -> new String[] { "4_Factur-X_1.08_EXTENDED", "EXTENDED" };
            default -> new String[] { "3_Factur-X_1.08_EN16931", "EN16931" };
        };
        String folder = documentation + "/zugferd240en/Schema/" + m[0];
        return new String[] { folder + "/FACTUR-X_" + m[1] + ".xsd", folder + "/_XSLT_" + m[1] + "/FACTUR-X_" + m[1] + ".xslt" };
    }

    static String check(File file, String documentation, String compiled) throws Exception {
        String[] name = file.getName().split("\\."), rules = rules(name[1], name[2], documentation, compiled);
        Set<String> messages = new LinkedHashSet<>();
        Schema schema;
        synchronized (SCHEMAS) {
            schema = SCHEMAS.get(rules[0]);
            if (schema == null) {
                schema = SchemaFactory.newInstance(XMLConstants.W3C_XML_SCHEMA_NS_URI).newSchema(new File(rules[0]));
                SCHEMAS.put(rules[0], schema);
            }
        }
        Validator validator = schema.newValidator();
        validator.setErrorHandler(new org.xml.sax.ErrorHandler() {
            public void warning(org.xml.sax.SAXParseException e) { }
            public void error(org.xml.sax.SAXParseException e) { messages.add("XSD " + e.getMessage()); }
            public void fatalError(org.xml.sax.SAXParseException e) { messages.add("XSD " + e.getMessage()); }
        });
        try {
            validator.validate(new StreamSource(file));
        } catch (org.xml.sax.SAXException e) {
            messages.add("XSD " + e.getMessage());
        }
        if (rules[1] != null) {
            XsltExecutable xslt;
            synchronized (RULES) {
                xslt = RULES.get(rules[1]);
                if (xslt == null) {
                    xslt = SAXON.newXsltCompiler().compile(new StreamSource(new File(rules[1])));
                    RULES.put(rules[1], xslt);
                }
            }
            XdmDestination report = new XdmDestination();
            xslt.load30().transform(new StreamSource(file), report);
            XPathCompiler xpath = SAXON.newXPathCompiler();
            xpath.declareNamespace("svrl", "http://purl.oclc.org/dsdl/svrl");
            for (XdmItem item : xpath.evaluate("//svrl:failed-assert[not(@flag = ('warning', 'information'))]|//svrl:successful-report[not(@flag = ('warning', 'information'))]", report.getXdmNode())) {
                messages.add("SCH " + xpath.evaluateSingle("normalize-space(svrl:text[1])", item).getStringValue());
            }
        }
        return String.join(" | ", messages).replaceAll("[\\t\\r\\n]+", " ");
    }
}
