%dw 2.0
input payload application/json
output application/xml
---
root: {
    (payload map { item @(n: $): $ })
}
