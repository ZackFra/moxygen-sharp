%dw 2.0
input records application/json
output application/apex
---
records map(record) -> { LastName: record.last } as Object {class: "Contact"}
