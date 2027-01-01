@IsTest
private class CoverageJsonStrictTest {
    public class JsonStrictLine {
        public String sku;
        public Integer quantity;

        public JsonStrictLine() {
        }
    }

    public class JsonStrictOrder {
        public String title;
        public String note;
        public JsonStrictLine featured;
        public List<JsonStrictLine> lines;
        public Account acct;
    }

    @IsTest
    static void deserializeStrictReadsKnownApexFields() {
        JsonStrictOrder restored = (JsonStrictOrder) JSON.deserializeStrict(
            '{"title":"Spring","note":"Hold"}',
            JsonStrictOrder.class
        );
        Assert.areEqual('Spring', restored.title, 'strict title');
        Assert.areEqual('Hold', restored.note, 'strict note');
    }

    @IsTest
    static void deserializeStrictAllowsMissingApexFields() {
        JsonStrictOrder restored = (JsonStrictOrder) JSON.deserializeStrict(
            '{"title":"Spring"}',
            JsonStrictOrder.class
        );
        Assert.areEqual('Spring', restored.title, 'partial title');
        Assert.areEqual(null, restored.note, 'missing field stays null');
    }

    @IsTest
    static void deserializeIgnoresUnknownApexFields() {
        JsonStrictOrder restored = (JsonStrictOrder) JSON.deserialize(
            '{"title":"Spring","unknown":"skip"}',
            JsonStrictOrder.class
        );
        Assert.areEqual('Spring', restored.title, 'lenient title');
        Assert.areEqual(null, restored.note, 'unknown field is ignored');
    }

    @IsTest
    static void deserializeStrictRejectsUnknownApexFields() {
        Boolean thrown = false;
        try {
            JSON.deserializeStrict('{"title":"Spring","unknown":"nope"}', JsonStrictOrder.class);
        } catch (JSONException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('Unknown field'), 'unknown Apex field message');
            Assert.isTrue(error.getMessage().contains('unknown'), 'unknown Apex field name');
        }
        Assert.isTrue(thrown, 'strict deserialize throws for unknown Apex field');
    }

    @IsTest
    static void deserializeStrictRejectsNestedUnknownApexFields() {
        Boolean thrown = false;
        try {
            JSON.deserializeStrict(
                '{"title":"Spring","featured":{"sku":"DESK","quantity":2,"color":"oak"}}',
                JsonStrictOrder.class
            );
        } catch (JSONException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('Unknown field'), 'nested unknown field message');
            Assert.isTrue(error.getMessage().contains('color'), 'nested unknown field name');
        }
        Assert.isTrue(thrown, 'strict deserialize throws for nested unknown Apex field');
    }

    @IsTest
    static void deserializeStrictRejectsUnknownFieldsInLists() {
        Boolean thrown = false;
        try {
            JSON.deserializeStrict(
                '{"title":"Spring","lines":[{"sku":"DESK","quantity":2,"extra":true}]}',
                JsonStrictOrder.class
            );
        } catch (JSONException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('extra'), 'list item unknown field');
        }
        Assert.isTrue(thrown, 'strict deserialize throws for unknown list item field');
    }

    @IsTest
    static void deserializeStrictReadsSObjectFields() {
        Account restored = (Account) JSON.deserializeStrict(
            '{"attributes":{"type":"Account"},"Name":"Strict Co"}',
            Account.class
        );
        Assert.areEqual('Strict Co', restored.Name, 'strict sobject name');
    }

    @IsTest
    static void deserializeIgnoresUnknownSObjectFields() {
        Account restored = (Account) JSON.deserialize(
            '{"Name":"Lenient Co","NotAColumn":"skip"}',
            Account.class
        );
        Assert.areEqual('Lenient Co', restored.Name, 'lenient sobject name');
    }

    @IsTest
    static void deserializeStrictRejectsUnknownSObjectFields() {
        Boolean thrown = false;
        try {
            JSON.deserializeStrict('{"Name":"Strict Co","NotAColumn":"nope"}', Account.class);
        } catch (JSONException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('No such column'), 'unknown sobject column message');
            Assert.isTrue(error.getMessage().contains('NotAColumn'), 'unknown sobject column name');
        }
        Assert.isTrue(thrown, 'strict deserialize throws for unknown sobject field');
    }

    @IsTest
    static void deserializeStrictRejectsNestedUnknownSObjectFields() {
        Boolean thrown = false;
        try {
            JSON.deserializeStrict(
                '{"title":"Spring","acct":{"attributes":{"type":"Account"},"Name":"Nested Co","NotAColumn":"nope"}}',
                JsonStrictOrder.class
            );
        } catch (JSONException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('NotAColumn'), 'nested sobject unknown column');
        }
        Assert.isTrue(thrown, 'strict deserialize throws for nested unknown sobject field');
    }

    @IsTest
    static void deserializeStrictRoundTripsNestedObjects() {
        JsonStrictLine featured = new JsonStrictLine();
        featured.sku = 'DESK';
        featured.quantity = 2;
        JsonStrictOrder order = new JsonStrictOrder();
        order.title = 'Spring';
        order.note = null;
        order.featured = featured;
        order.lines = new List<JsonStrictLine>{ featured };
        order.acct = new Account(Name = 'Strict Co');

        JsonStrictOrder restored = (JsonStrictOrder) JSON.deserializeStrict(
            JSON.serialize(order),
            JsonStrictOrder.class
        );
        Assert.areEqual('Spring', restored.title, 'round trip title');
        Assert.areEqual('DESK', restored.featured.sku, 'round trip nested class');
        Assert.areEqual(1, restored.lines.size(), 'round trip list size');
        Assert.areEqual('Strict Co', restored.acct.Name, 'round trip nested sobject');
    }
}
