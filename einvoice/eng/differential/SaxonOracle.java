// Runs the official compiled rule files, or single XPath expressions, with Saxon-HE and writes what they say as
// JSON lines. Started from source: java -cp 'saxon/*' SaxonOracle.java <mode> ...
//   svrl  <rules.xslt> <list of xml files> <out.jsonl> [threads]
//   xpath <expressions.jsonl> <out.jsonl>       each line ["<xml/>", "expression", ...]
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.util.*;
import java.util.concurrent.*;
import javax.xml.transform.stream.StreamSource;
import net.sf.saxon.s9api.*;

public class SaxonOracle {
    static final String SVRL = "http://purl.oclc.org/dsdl/svrl";

    public static void main(String[] a) throws Exception {
        if (a[0].equals("svrl")) svrl(a[1], a[2], a[3], a.length > 4 ? Integer.parseInt(a[4]) : 2);
        else xpath(a[1], a[2]);
    }

    static void svrl(String xslt, String list, String out, int threads) throws Exception {
        Processor p = new Processor(false);
        XsltCompiler c = p.newXsltCompiler();
        c.setErrorReporter(e -> { if (!e.isWarning()) System.err.println(e.getMessage()); });
        XsltExecutable x = c.compile(new StreamSource(new File(xslt)));
        List<String> files = Files.readAllLines(Path.of(list));
        ExecutorService pool = Executors.newFixedThreadPool(threads);
        List<Future<String>> results = new ArrayList<>();
        for (String f : files) results.add(pool.submit(() -> one(p, x, f)));
        try (Writer w = new OutputStreamWriter(new BufferedOutputStream(new FileOutputStream(out)), StandardCharsets.UTF_8)) {
            for (Future<String> r : results) { w.write(r.get()); w.write('\n'); }
        }
        pool.shutdown();
    }

    static String one(Processor p, XsltExecutable x, String file) {
        StringBuilder sb = new StringBuilder("{\"file\":").append(q(file));
        try {
            DocumentBuilder b = p.newDocumentBuilder();
            XdmNode doc = b.build(new StreamSource(new File(file)));
            Xslt30Transformer t = x.load30();
            t.setErrorReporter(e -> { });
            t.setMessageHandler(m -> { });
            t.setGlobalContextItem(doc);
            XdmDestination d = new XdmDestination();
            t.applyTemplates(doc, d);
            sb.append(",\"findings\":[");
            boolean first = true;
            for (XdmSequenceIterator<XdmNode> it = d.getXdmNode().axisIterator(Axis.DESCENDANT); it.hasNext(); ) {
                XdmNode n = it.next();
                if (n.getNodeKind() != XdmNodeKind.ELEMENT || !n.getNodeName().getNamespaceURI().equals(SVRL)) continue;
                String name = n.getNodeName().getLocalName();
                if (!name.equals("failed-assert") && !name.equals("successful-report")) continue;
                if (!first) sb.append(',');
                first = false;
                sb.append("{\"report\":").append(name.equals("successful-report"));
                for (String at : new String[] {"id", "flag", "role", "location", "test"}) {
                    String v = n.getAttributeValue(new QName(at));
                    if (v != null) sb.append(",\"").append(at).append("\":").append(q(v));
                }
                String text = "";
                for (XdmSequenceIterator<XdmNode> k = n.axisIterator(Axis.CHILD, new QName(SVRL, "text")); k.hasNext(); ) text = k.next().getStringValue();
                sb.append(",\"text\":").append(q(text)).append('}');
            }
            sb.append(']');
        } catch (SaxonApiException e) {
            sb.append(",\"error\":").append(q(e.getErrorCode() == null ? "?" : e.getErrorCode().getLocalName())).append(",\"message\":").append(q(String.valueOf(e.getMessage())));
        } catch (Throwable e) {
            sb.append(",\"error\":\"JAVA\",\"message\":").append(q(e.toString()));
        }
        return sb.append('}').toString();
    }

    static void xpath(String in, String out) throws Exception {
        Processor p = new Processor(false);
        try (BufferedReader r = Files.newBufferedReader(Path.of(in)); Writer w = Files.newBufferedWriter(Path.of(out))) {
            for (String line; (line = r.readLine()) != null; ) {
                Object[] parsed = parse(line);
                XdmNode doc = p.newDocumentBuilder().build(new StreamSource(new StringReader((String) parsed[0])));
                StringBuilder sb = new StringBuilder("[");
                for (int i = 1; i < parsed.length; i++) {
                    if (i > 1) sb.append(',');
                    sb.append(eval(p, doc, (String) parsed[i]));
                }
                w.write(sb.append("]\n").toString());
            }
        }
    }

    static String eval(Processor p, XdmNode doc, String expr) {
        try {
            XPathCompiler c = p.newXPathCompiler();
            c.declareNamespace("p", "urn:p");
            c.declareNamespace("xs", "http://www.w3.org/2001/XMLSchema");
            c.setWarningHandler(e -> { });
            XPathSelector s = c.compile(expr).load();
            s.setContextItem(doc);
            StringBuilder sb = new StringBuilder();
            for (XdmItem i : s) {
                if (sb.length() != 0) sb.append(" | ");
                if (i.isAtomicValue()) {
                    XdmAtomicValue v = (XdmAtomicValue) i;
                    sb.append(v.getPrimitiveTypeName().getLocalName()).append(':').append(v.getStringValue());
                } else {
                    XdmNode n = (XdmNode) i;
                    sb.append(n.getNodeKind()).append(':').append(n.getNodeName() == null ? "" : n.getNodeName().getLocalName()).append(':').append(n.getStringValue());
                }
            }
            return q(sb.toString());
        } catch (SaxonApiException e) {
            return q("ERR " + (e.getErrorCode() == null ? "?" : e.getErrorCode().getLocalName()) + (Boolean.getBoolean("verbose") ? " " + e.getMessage() : ""));
        } catch (Throwable e) {
            return q("ERR JAVA " + e);
        }
    }

    // Reads the one JSON shape the generator writes: an array of strings.
    static Object[] parse(String s) {
        List<Object> all = new ArrayList<>();
        for (int i = 0; i < s.length(); i++) {
            if (s.charAt(i) != '"') continue;
            StringBuilder sb = new StringBuilder();
            for (i++; s.charAt(i) != '"'; i++) {
                char c = s.charAt(i);
                if (c != '\\') { sb.append(c); continue; }
                c = s.charAt(++i);
                switch (c) {
                    case 'n': sb.append('\n'); break;
                    case 'r': sb.append('\r'); break;
                    case 't': sb.append('\t'); break;
                    case 'b': sb.append('\b'); break;
                    case 'f': sb.append('\f'); break;
                    case 'u': sb.append((char) Integer.parseInt(s.substring(i + 1, i + 5), 16)); i += 4; break;
                    default: sb.append(c);
                }
            }
            all.add(sb.toString());
        }
        return all.toArray();
    }

    static String q(String s) {
        StringBuilder sb = new StringBuilder("\"");
        for (char c : s.toCharArray()) {
            if (c == '"' || c == '\\') sb.append('\\').append(c);
            else if (c < ' ' || c > '~') sb.append(String.format("\\u%04x", (int) c));
            else sb.append(c);
        }
        return sb.append('"').toString();
    }
}
