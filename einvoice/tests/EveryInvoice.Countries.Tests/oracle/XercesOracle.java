import java.io.*;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.util.*;
import java.util.stream.*;
import javax.xml.XMLConstants;
import javax.xml.parsers.SAXParserFactory;
import javax.xml.transform.sax.SAXSource;
import javax.xml.transform.stream.StreamSource;
import javax.xml.validation.*;
import org.w3c.dom.ls.*;
import org.xml.sax.*;

/**
 * XSD verdicts of the Xerces that ships with Java, one line per file: valid|invalid, tab, file,
 * tab, first error. Used as the reference for our own XSD step.
 *
 *   java XercesOracle.java &lt;main.xsd&gt; &lt;folder for imports given by URL&gt; &lt;list of files&gt; &lt;out&gt;
 */
public class XercesOracle {
    public static void main(String[] args) throws Exception {
        // The limits protect servers from hostile schemas. The FA(3) schema has maxOccurs="50000".
        for (String limit : new String[] {"maxOccurLimit", "entityExpansionLimit", "elementAttributeLimit", "maxElementDepth", "maxGeneralEntitySizeLimit", "totalEntitySizeLimit"})
            System.setProperty("jdk.xml." + limit, "0");
        File main = new File(args[0]);
        File imports = new File(args[1]);
        SchemaFactory factory = SchemaFactory.newInstance(XMLConstants.W3C_XML_SCHEMA_NS_URI);
        factory.setFeature(XMLConstants.FEATURE_SECURE_PROCESSING, false);
        factory.setResourceResolver((type, ns, publicId, systemId, base) -> {
            if (systemId == null || !systemId.startsWith("http")) return null;
            File local = new File(imports, systemId.substring(systemId.lastIndexOf('/') + 1));
            return local.exists() ? new Input(local) : null;
        });
        long start = System.currentTimeMillis();
        Schema schema = factory.newSchema(new StreamSource(main));
        System.err.println("schema compiled in " + (System.currentTimeMillis() - start) + " ms");

        SAXParserFactory parsers = SAXParserFactory.newInstance();
        parsers.setNamespaceAware(true);
        parsers.setFeature("http://apache.org/xml/features/disallow-doctype-decl", true);
        List<String> files = Files.readAllLines(Paths.get(args[2])).stream().filter(l -> !l.isBlank()).collect(Collectors.toList());
        List<String> lines = files.parallelStream().map(file -> {
            String[] error = new String[1];
            try {
                XMLReader reader = parsers.newSAXParser().getXMLReader();
                Validator validator = schema.newValidator();
                validator.setErrorHandler(new ErrorHandler() {
                    public void warning(SAXParseException e) { }
                    public void error(SAXParseException e) { if (error[0] == null) error[0] = e.getMessage(); }
                    public void fatalError(SAXParseException e) throws SAXException { throw e; }
                });
                InputSource source = new InputSource(new FileInputStream(file));
                source.setSystemId(new File(file).toURI().toString());
                validator.validate(new SAXSource(reader, source));
            } catch (Exception e) {
                if (error[0] == null) error[0] = "not readable: " + e.getMessage();
            }
            return (error[0] == null ? "valid" : "invalid") + "\t" + file + "\t"
                + (error[0] == null ? "" : error[0].replaceAll("[\\t\\r\\n]+", " "));
        }).collect(Collectors.toList());
        Files.write(Paths.get(args[3]), lines, StandardCharsets.UTF_8);
        System.err.println(files.size() + " files in " + (System.currentTimeMillis() - start) + " ms");
    }

    /** A resolved schema file. */
    static class Input implements LSInput {
        private final File file;
        Input(File file) { this.file = file; }
        public InputStream getByteStream() { try { return new FileInputStream(file); } catch (IOException e) { throw new UncheckedIOException(e); } }
        public String getSystemId() { return file.toURI().toString(); }
        public Reader getCharacterStream() { return null; }
        public String getStringData() { return null; }
        public String getPublicId() { return null; }
        public String getBaseURI() { return null; }
        public String getEncoding() { return null; }
        public boolean getCertifiedText() { return false; }
        public void setByteStream(InputStream s) { }
        public void setCharacterStream(Reader r) { }
        public void setStringData(String s) { }
        public void setSystemId(String s) { }
        public void setPublicId(String s) { }
        public void setBaseURI(String s) { }
        public void setEncoding(String s) { }
        public void setCertifiedText(boolean b) { }
    }
}
