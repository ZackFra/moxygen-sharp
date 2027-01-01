@IsTest
private class CoverageJsonMoreTest {
    public class JsonMoreLine {
        public String sku;
        public Integer quantity;
        public String note;

        public JsonMoreLine() {
        }

        public JsonMoreLine(String sku, Integer quantity, String note) {
            this.sku = sku;
            this.quantity = quantity;
            this.note = note;
        }
    }

    public class JsonMoreOrder {
        public String title;
        public String missing;
        public Date opened;
        public Datetime stamped;
        public Blob payload;
        public JsonMoreLine featured;
        public List<JsonMoreLine> lines;
        public Map<String, JsonMoreLine> bySku;
    }

    @IsTest
    static void serializeSuppressesApexObjectNulls() {
        JsonMoreOrder order = new JsonMoreOrder();
        order.title = 'Spring';
        order.missing = null;

        String included = JSON.serialize(order);
        Assert.isTrue(included.contains('missing'), 'default serialize keeps null Apex fields');

        String suppressed = JSON.serialize(order, true);
        Assert.isFalse(suppressed.contains('missing'), 'suppressApexObjectNulls omits null Apex fields');
        Assert.isTrue(suppressed.contains('Spring'), 'suppressApexObjectNulls keeps populated fields');

        String prettySuppressed = JSON.serializePretty(order, true);
        Assert.isFalse(prettySuppressed.contains('missing'), 'pretty suppress omits null Apex fields');
        Assert.isTrue(prettySuppressed.contains(' : '), 'pretty suppress still uses Salesforce spacing');
    }

    @IsTest
    static void serializeKeepsMapAndListNullsWhenSuppressing() {
        Map<String, Object> values = new Map<String, Object>{
            'keep' => 'yes',
            'empty' => null
        };
        String mapJson = JSON.serialize(values, true);
        Assert.isTrue(mapJson.contains('"empty"'), 'map null keys stay when suppressApexObjectNulls is true');
        Assert.isTrue(mapJson.contains('null'), 'map null values stay when suppressApexObjectNulls is true');

        List<String> items = new List<String>{ 'a', null, 'c' };
        String listJson = JSON.serialize(items, true);
        Assert.isTrue(listJson.contains('null'), 'list null entries stay when suppressApexObjectNulls is true');
    }

    @IsTest
    static void serializeWritesSalesforceDateDatetimeAndBlob() {
        Date opened = Date.newInstance(2024, 1, 15);
        Datetime stamped = Datetime.newInstanceGmt(2024, 1, 15, 8, 30, 0);
        Blob payload = Blob.valueOf('Hello');

        Assert.areEqual('"2024-01-15"', JSON.serialize(opened), 'date serializes as yyyy-MM-dd');
        Assert.areEqual('"2024-01-15T08:30:00.000Z"', JSON.serialize(stamped), 'datetime serializes as GMT ISO-8601');
        Assert.areEqual('"SGVsbG8="', JSON.serialize(payload), 'blob serializes as Base64');

        JsonMoreOrder order = new JsonMoreOrder();
        order.opened = opened;
        order.stamped = stamped;
        order.payload = payload;
        Map<String, Object> decoded = (Map<String, Object>) JSON.deserializeUntyped(JSON.serialize(order));
        Assert.areEqual('2024-01-15', decoded.get('opened'), 'date field');
        Assert.areEqual('2024-01-15T08:30:00.000Z', decoded.get('stamped'), 'datetime field');
        Assert.areEqual('SGVsbG8=', decoded.get('payload'), 'blob field');
    }

    @IsTest
    static void serializePrettyUsesSalesforceSpacing() {
        Map<String, Object> sample = new Map<String, Object>{ 'foo' => 'bar' };
        Assert.areEqual(
            '{\n' +
            '  "foo" : "bar"\n' +
            '}',
            JSON.serializePretty(sample),
            'pretty object spacing'
        );

        List<Integer> numbers = new List<Integer>{ 1, 2, 3 };
        Assert.areEqual('[ 1, 2, 3 ]', JSON.serializePretty(numbers), 'pretty scalar array spacing');

        JsonMoreOrder order = new JsonMoreOrder();
        order.title = 'Spring';
        String pretty = JSON.serializePretty(order);
        Assert.isTrue(pretty.contains('"title" : "Spring"'), 'pretty Apex object spacing');
        Assert.isTrue(pretty.contains('\n'), 'pretty Apex object is indented');
    }

    @IsTest
    static void deserializeRoundTripsNestedCustomClass() {
        JsonMoreLine featured = new JsonMoreLine('DESK', 2, null);
        JsonMoreLine extra = new JsonMoreLine('CHAIR', 4, 'Rush');
        JsonMoreOrder order = new JsonMoreOrder();
        order.title = 'Spring';
        order.missing = null;
        order.opened = Date.newInstance(2024, 5, 6);
        order.stamped = Datetime.newInstanceGmt(2024, 5, 6, 9, 0, 0);
        order.payload = Blob.valueOf('Hello');
        order.featured = featured;
        order.lines = new List<JsonMoreLine>{ featured, extra };
        order.bySku = new Map<String, JsonMoreLine>{ 'DESK' => featured, 'CHAIR' => extra };

        JsonMoreOrder restored = (JsonMoreOrder) JSON.deserialize(JSON.serialize(order), JsonMoreOrder.class);
        Assert.areEqual('Spring', restored.title, 'round trip title');
        Assert.areEqual(null, restored.missing, 'round trip null field');
        Assert.areEqual(Date.newInstance(2024, 5, 6), restored.opened, 'round trip date');
        Assert.areEqual(Datetime.newInstanceGmt(2024, 5, 6, 9, 0, 0), restored.stamped, 'round trip datetime');
        Assert.areEqual('Hello', restored.payload.toString(), 'round trip blob');
        Assert.areEqual('DESK', restored.featured.sku, 'round trip nested class');
        Assert.areEqual(2, restored.lines.size(), 'round trip list size');
        Assert.areEqual('CHAIR', restored.lines[1].sku, 'round trip list item');
        Assert.areEqual(4, restored.bySku.get('CHAIR').quantity, 'round trip map item');
    }
}
