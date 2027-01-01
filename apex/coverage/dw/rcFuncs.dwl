%dw 2.0
import dw::core::Strings
input payload application/json
output application/json
fun rename(key: Key) = key match {
    case "a" -> "alpha"
    else -> (key)
}
---
payload map (row) -> row mapObject (value, key) -> { (rename(key)): Strings::pluralize(value) }
