<schema xmlns="http://purl.oclc.org/dsdl/schematron" queryBinding="xslt2">
  <ns prefix="ubl" uri="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2"/>
  <ns prefix="cac" uri="urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2"/>
  <ns prefix="cbc" uri="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2"/>
  <pattern>
    <rule context="/ubl:Invoice">
      <assert id="OUR-1" flag="fatal" test="starts-with(cac:OrderReference/cbc:ID, 'PO-')">[OUR-1] The order number must start with PO-.</assert>
    </rule>
  </pattern>
</schema>
