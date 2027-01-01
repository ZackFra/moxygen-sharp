@IsTest
private class CoverageJsonSerializeTest {
    public class InvoiceStatement {
        Long invoiceNumber;
        Datetime statementDate;
        Decimal totalPrice;
        String note;

        public InvoiceStatement(Long invoiceNumber, Datetime statementDate, Decimal totalPrice, String note) {
            this.invoiceNumber = invoiceNumber;
            this.statementDate = statementDate;
            this.totalPrice = totalPrice;
            this.note = note;
        }
    }

    public class LineItem {
        String sku;
        Integer quantity;

        public LineItem(String sku, Integer quantity) {
            this.sku = sku;
            this.quantity = quantity;
        }
    }

    public class OrderEnvelope {
        public String title { get; set; }
        String owner;
        private String channel;
        LineItem featured;
        List<LineItem> lines;
        Map<String, LineItem> bySku;
        Account account;
        String missing;

        public void populate(LineItem featured, LineItem extra, Account account) {
            this.title = 'Spring';
            this.owner = 'Ada';
            this.channel = 'Web';
            this.featured = featured;
            this.lines = new List<LineItem>();
            this.lines.add(featured);
            this.lines.add(extra);
            this.bySku = new Map<String, LineItem>{ 'DESK' => featured, 'CHAIR' => extra };
            this.account = account;
            this.missing = null;
        }
    }

    @IsTest
    static void serializeWalksPublicAndPrivateInstanceFields() {
        InvoiceStatement invoice = new InvoiceStatement(
            7,
            Datetime.newInstanceGmt(2024, 1, 15, 8, 30, 0),
            25.5,
            'Rush'
        );

        Map<String, Object> decoded = (Map<String, Object>) JSON.deserializeUntyped(JSON.serialize(invoice));
        Assert.areEqual(7, decoded.get('invoiceNumber'), 'private long field');
        Assert.areEqual(25.5, decoded.get('totalPrice'), 'private decimal field');
        Assert.areEqual('Rush', decoded.get('note'), 'private string field');
        Assert.isTrue(decoded.containsKey('statementDate'), 'datetime field is present');
        Assert.isFalse(JSON.serialize(invoice).contains('InvoiceStatement'), 'payload is an object, not a type name');
    }

    @IsTest
    static void serializeIncludesNestedObjectsListsMapsAndSObjects() {
        LineItem featured = new LineItem('DESK', 2);
        LineItem extra = new LineItem('CHAIR', 4);
        OrderEnvelope envelope = new OrderEnvelope();
        envelope.populate(featured, extra, new Account(Name = 'Serialize Co'));

        Map<String, Object> decoded = (Map<String, Object>) JSON.deserializeUntyped(JSON.serialize(envelope));
        Assert.areEqual('Spring', decoded.get('title'), 'public property');
        Assert.areEqual('Ada', decoded.get('owner'), 'package field');
        Assert.areEqual('Web', decoded.get('channel'), 'private field');
        Assert.isTrue(decoded.containsKey('missing'), 'null instance field is included');
        Assert.areEqual(null, decoded.get('missing'), 'null instance field value');

        Map<String, Object> nested = (Map<String, Object>) decoded.get('featured');
        Assert.areEqual('DESK', nested.get('sku'), 'nested custom object');
        Assert.areEqual(2, nested.get('quantity'), 'nested quantity');

        Object linesValue = decoded.get('lines');
        List<Object> lines = (List<Object>) linesValue;
        Assert.areEqual(2, lines.size(), 'list of custom objects');
        Map<String, Object> second = (Map<String, Object>) lines[1];
        Assert.areEqual('CHAIR', second.get('sku'), 'second list item');

        Map<String, Object> bySku = (Map<String, Object>) decoded.get('bySku');
        Map<String, Object> mapped = (Map<String, Object>) bySku.get('CHAIR');
        Assert.areEqual(4, mapped.get('quantity'), 'map of custom objects');

        Map<String, Object> account = (Map<String, Object>) decoded.get('account');
        Map<String, Object> attributes = (Map<String, Object>) account.get('attributes');
        Assert.areEqual('Account', attributes.get('type'), 'nested sobject type');
        Assert.areEqual('Serialize Co', account.get('Name'), 'nested sobject name');
    }

    @IsTest
    static void serializeListKeepsSObjectAttributes() {
        List<Account> accounts = new List<Account>{ new Account(Name = 'List Co') };
        Object raw = JSON.deserializeUntyped(JSON.serialize(accounts));
        List<Object> decoded = (List<Object>) raw;
        Map<String, Object> account = (Map<String, Object>) decoded[0];
        Map<String, Object> attributes = (Map<String, Object>) account.get('attributes');
        Assert.areEqual('Account', attributes.get('type'), 'list sobject type');
        Assert.areEqual('List Co', account.get('Name'), 'list sobject name');
    }

    @IsTest
    static void serializePrettyWalksCustomClassFields() {
        InvoiceStatement invoice = new InvoiceStatement(
            3,
            Datetime.newInstanceGmt(2024, 5, 6, 9, 0, 0),
            10,
            'Hold'
        );
        String pretty = JSON.serializePretty(invoice);
        Assert.isTrue(pretty.contains('\n'), 'pretty json is indented');
        Assert.isTrue(pretty.contains('invoiceNumber'), 'pretty json includes private field');
        Assert.isTrue(pretty.contains('totalPrice'), 'pretty json includes decimal field');

        Map<String, Object> decoded = (Map<String, Object>) JSON.deserializeUntyped(pretty);
        Assert.areEqual(3, decoded.get('invoiceNumber'), 'pretty round trip');
        Assert.areEqual(10, decoded.get('totalPrice'), 'pretty decimal');
    }
}
