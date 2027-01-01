%dw 2.0
import orElse, try from dw::Runtime
import appendIfMissing from dw::core::Strings
input payload application/json
output application/json
var clean = (item) -> item mapObject ((value, key) ->
    if (value matches /\d\d\d\d-\d\d-\d\d/) { (key): try(() -> value as Date) orElse "bad" }
    else { (key): appendIfMissing("" ++ value, "!") }
)
---
payload map (row) -> "" ++ row.kind match {
    case matches /(.*\.|)Thing/ -> { kind: $[0], data: clean(row.data) }
    else -> { kind: $ }
}
