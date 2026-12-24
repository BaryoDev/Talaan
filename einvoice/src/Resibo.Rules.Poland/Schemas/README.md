# FA(3) schema files

Unmodified files of the Polish Ministry of Finance, structure FA(3), version 1-0E.

- Source: https://github.com/CIRFMF/ksef-docs, commit ac7de0f7e8322fb832c75b37db33003a0e7843d2
- Licence: MIT, see LICENSE.txt in this folder (Copyright (c) 2025 Ministerstwo Finansów)

The main schema imports `StrukturyDanych_v10-0E.xsd` by an http address. The library never goes
to the network: when it loads the schema it points that one import to the copy in `bazowe/`. The
file itself is not changed.
