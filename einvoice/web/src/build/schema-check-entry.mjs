// Bundled by build.sh into lib/schema-check.js. libxml2 is an independent XML Schema engine.
import { XmlDocument, XsdValidator, XmlBufferInputProvider, xmlRegisterInputProvider, ParseOption } from "libxml2-wasm";

const provider = new XmlBufferInputProvider({});
xmlRegisterInputProvider(provider);
const schemas = new Map();
const strict = { option: ParseOption.XML_PARSE_NONET | ParseOption.XML_PARSE_NO_XXE | ParseOption.XML_PARSE_BIG_LINES };

// files: { "xsd/maindoc/UBL-Invoice-2.1.xsd": "<xsd:schema ...>", ... }
export function addSchemaFiles(files) {
  const encoder = new TextEncoder();
  for (const [path, text] of Object.entries(files)) provider.addBuffer(path, encoder.encode(text));
  schemas.files = { ...schemas.files, ...files };
}

function details(error) {
  const list = error.details?.length ? error.details : [{ message: error.message, line: null }];
  return list.map((d) => ({ message: d.message.trim(), line: d.line > 0 ? d.line : null }));
}

// Returns { wellFormed, valid, errors: [{ message, line }] }. With no schema: only well-formedness.
export function checkFormat(xml, schemaPath) {
  let doc;
  try { doc = typeof xml === "string" ? XmlDocument.fromString(xml, strict) : XmlDocument.fromBuffer(xml, strict); }
  catch (error) { return { wellFormed: false, valid: false, errors: details(error) }; }
  try {
    if (!schemaPath) return { wellFormed: true, valid: null, errors: [] };
    if (!schemas.has(schemaPath)) {
      const source = XmlDocument.fromString(schemas.files[schemaPath], { ...strict, url: schemaPath });
      schemas.set(schemaPath, XsdValidator.fromDoc(source));
      source.dispose();
    }
    try { schemas.get(schemaPath).validate(doc); return { wellFormed: true, valid: true, errors: [] }; }
    catch (error) { return { wellFormed: true, valid: false, errors: details(error) }; }
  } finally { doc.dispose(); }
}
