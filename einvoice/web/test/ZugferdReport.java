import java.io.*;
import java.nio.file.*;
import java.util.*;
import javax.xml.XMLConstants;
import javax.xml.transform.*;
import javax.xml.transform.stream.*;
import javax.xml.validation.*;
import org.xml.sax.*;

/**
 * There is no official checking program for ZUGFeRD. This runs its official files with Java's own
 * XML Schema engine and with Saxon for Java, and writes the result in the few words of a KoSIT
 * report that official-vs-java.mjs reads.
 * Usage: java -cp validator-standalone.jar ZugferdReport.java <rules folder of a version> <profile file name> <schema folder> <out> <files...>
 */
class ZugferdReport {
    public static void main(String[] args) throws Exception {
        var schemas = SchemaFactory.newInstance(XMLConstants.W3C_XML_SCHEMA_NS_URI, "com.sun.org.apache.xerces.internal.jaxp.validation.XMLSchemaFactory", null);
        var schema = schemas.newSchema(Path.of(args[0], "xsd", args[2], args[1] + ".xsd").toFile());
        var rules = new net.sf.saxon.TransformerFactoryImpl().newTemplates(new StreamSource(Path.of(args[0], "xslt", args[1] + ".xslt").toFile()));
        for (var file : Arrays.asList(args).subList(4, args.length)) {
            var valid = new boolean[] { true };
            var validator = schema.newValidator();
            validator.setErrorHandler(new ErrorHandler() {
                public void warning(SAXParseException e) { }
                public void error(SAXParseException e) { valid[0] = false; }
                public void fatalError(SAXParseException e) throws SAXException { throw e; }
            });
            validator.validate(new StreamSource(new File(file)));
            var svrl = new StringWriter();
            var report = new StringBuilder();
            var accepted = valid[0];
            try {
                rules.newTransformer().transform(new StreamSource(new File(file)), new StreamResult(svrl));
            } catch (TransformerException stopped) {
                // Some rules break off when an element that may appear once appears twice.
                svrl = new StringWriter();
                accepted = false;
            }
            if (!valid[0]) report.append("<rep:message id=\"val-xsd\" code=\"format\"/>\n");
            var found = java.util.regex.Pattern.compile("<svrl:(?:failed-assert|successful-report)\\b([^>]*)>").matcher(svrl.toString());
            while (found.find()) {
                var id = java.util.regex.Pattern.compile("\\sid=\"([^\"]*)\"").matcher(found.group(1));
                report.append("<rep:message id=\"val-sch\" code=\"").append(id.find() ? id.group(1) : "UNSPECIFIC").append("\"/>\n");
                if (!found.group(1).contains("flag=\"warning\"")) accepted = false;
            }
            report.append(accepted ? "<rep:accept></rep:accept>" : "<rep:reject></rep:reject>");
            var name = Path.of(file).getFileName().toString().replaceAll("\\.xml$", "");
            Files.writeString(Path.of(args[3], name + "-report.xml"), report);
        }
    }
}
