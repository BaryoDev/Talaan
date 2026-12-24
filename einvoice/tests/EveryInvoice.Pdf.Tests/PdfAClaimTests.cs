using System.Text;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace s2industries.ZUGFeRD.PDF.Test
{
    /// <summary>What the metadata of a saved file claims. eng/verapdf/check.sh checks the files themselves.</summary>
    [TestClass]
    public class PdfAClaimTests : TestBase
    {
        private static string _SaveAndReadMetadata(ZUGFeRDVersion version, string? password = null)
        {
            string source = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "dummy.pdf");
            using FileStream sourceStream = File.OpenRead(source);
            using MemoryStream target = new MemoryStream();
            if (password == null)
            {
                InvoicePdfProcessor.SaveToPdf(target, version, Profile.Comfort, ZUGFeRDFormats.CII, sourceStream, new InvoiceProvider().CreateInvoice());
                target.Position = 0;
                using PdfDocument document = PdfReader.Open(target, PdfDocumentOpenMode.Import);
                Assert.IsFalse(document.Internals.Catalog.Elements.ContainsKey("/StructTreeRoot"));
                Assert.AreEqual("EveryInvoice.Pdf", document.Info.Creator);
                return Encoding.UTF8.GetString(document.Internals.Catalog.Elements.GetDictionary("/Metadata")!.Stream.Value);
            }

            string path = Path.GetTempFileName();
            try
            {
                InvoicePdfProcessor.SaveToPdfAsync(path, version, Profile.Comfort, ZUGFeRDFormats.CII, source, new InvoiceProvider().CreateInvoice(), password).GetAwaiter().GetResult();
                using PdfDocument document = PdfReader.Open(path, password, PdfDocumentOpenMode.Import);
                return Encoding.UTF8.GetString(document.Internals.Catalog.Elements.GetDictionary("/Metadata")!.Stream.Value);
            }
            finally
            {
                File.Delete(path);
            }
        }


        [TestMethod]
        public void MetadataClaimsPdfA3b()
        {
            foreach (ZUGFeRDVersion version in new[] { ZUGFeRDVersion.Version1, ZUGFeRDVersion.Version20, ZUGFeRDVersion.Version23 })
            {
                string metadata = _SaveAndReadMetadata(version);
                StringAssert.Contains(metadata, "<pdfaid:part>3</pdfaid:part>");
                StringAssert.Contains(metadata, "<pdfaid:conformance>B</pdfaid:conformance>");
                Assert.IsFalse(metadata.Contains("{{"));
            }
        }


        [TestMethod]
        public void EncryptedFilesDoNotClaimPdfA()
        {
            string metadata = _SaveAndReadMetadata(ZUGFeRDVersion.Version23, "secret");
            Assert.IsFalse(metadata.Contains("pdfaid"));
            StringAssert.Contains(metadata, "<fx:ConformanceLevel>");
        }
    }
}
