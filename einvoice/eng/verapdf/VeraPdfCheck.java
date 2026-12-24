import java.io.File;
import java.io.FileInputStream;
import java.io.InputStream;
import java.util.Map;
import java.util.TreeMap;
import java.util.logging.LogManager;
import org.verapdf.gf.foundry.VeraGreenfieldFoundryProvider;
import org.verapdf.pdfa.Foundries;
import org.verapdf.pdfa.PDFAParser;
import org.verapdf.pdfa.PDFAValidator;
import org.verapdf.pdfa.flavours.PDFAFlavour;
import org.verapdf.pdfa.results.TestAssertion;
import org.verapdf.pdfa.results.ValidationResult;

/** Checks PDF files with veraPDF against the PDF/A level that they claim, or against the level given with --flavour. */
public final class VeraPdfCheck {
    public static void main(String[] args) throws Exception {
        LogManager.getLogManager().reset(); // the parser logs a line per odd glyph name
        VeraGreenfieldFoundryProvider.initialise();
        PDFAFlavour wanted = null;
        int files = 0, failed = 0;
        for (int i = 0; i < args.length; i++) {
            if (args[i].equals("--flavour")) {
                wanted = PDFAFlavour.fromString(args[++i]);
                continue;
            }
            files++;
            if (!check(new File(args[i]), wanted)) {
                failed++;
            }
        }
        System.out.println(files + " files, " + (files - failed) + " passed, " + failed + " failed");
        System.exit(files == 0 || failed > 0 ? 1 : 0);
    }

    private static boolean check(File file, PDFAFlavour wanted) {
        try (InputStream stream = new FileInputStream(file);
             PDFAParser parser = Foundries.defaultInstance().createParser(stream)) {
            PDFAFlavour flavour = wanted;
            if (flavour == null && !parser.getFlavours().isEmpty()) {
                flavour = parser.getFlavours().get(0);
            }
            if (flavour == null || flavour == PDFAFlavour.NO_FLAVOUR) {
                System.out.println("FAIL " + file.getName() + " claims no PDF/A level");
                return false;
            }
            ValidationResult result;
            try (PDFAValidator validator = Foundries.defaultInstance().createValidator(flavour, false)) {
                result = validator.validate(parser);
            }
            boolean passed = result.isCompliant() && flavour.getPart().getPartNumber() == 3;
            System.out.println((passed ? "PASS " : "FAIL ") + file.getName() + " PDF/A-" + flavour);
            Map<String, Integer> problems = new TreeMap<>();
            for (TestAssertion assertion : result.getTestAssertions()) {
                if (assertion.getStatus() == TestAssertion.Status.FAILED) {
                    problems.merge(assertion.getRuleId().getClause() + "-" + assertion.getRuleId().getTestNumber() + " " + assertion.getMessage()
                        + " [" + assertion.getErrorMessage() + "]", 1, Integer::sum);
                }
            }
            problems.forEach((problem, count) -> System.out.println("     " + count + "x " + problem));
            return passed;
        } catch (Exception e) {
            System.out.println("FAIL " + file.getName() + " " + e);
            return false;
        }
    }
}
