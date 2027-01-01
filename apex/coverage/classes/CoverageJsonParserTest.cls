@IsTest
private class CoverageJsonParserTest {
    public class JsonParserPerson {
        public String name;
        public String phone;

        public JsonParserPerson() {
        }
    }

    public class JsonParserLine {
        public String sku;
        public Integer quantity;

        public JsonParserLine() {
        }
    }

    public class JsonParserOrder {
        public String title;
        public String note;
        public JsonParserLine featured;
        public List<JsonParserLine> lines;
        public Account acct;
    }

    @IsTest
    static void readValueAsFollowsDocumentedPersonWalk() {
        String jsonContent =
            '{"person":{' +
                '"name":"John Smith",' +
                '"phone":"555-1212"}}';
        JSONParser parser = JSON.createParser(jsonContent);
        parser.nextToken();
        parser.nextToken();
        parser.nextToken();

        JsonParserPerson obj = (JsonParserPerson) parser.readValueAs(JsonParserPerson.class);
        Assert.areEqual('John Smith', obj.name, 'person name');
        Assert.areEqual('555-1212', obj.phone, 'person phone');
        Assert.areEqual(JSONToken.END_OBJECT, parser.getCurrentToken(), 'parser sits on the object end');
        Assert.areEqual(JSONToken.END_OBJECT, parser.nextToken(), 'next token closes the wrapper');
        Assert.areEqual(null, parser.nextToken(), 'parser is exhausted after the wrapper');
    }

    @IsTest
    static void readValueAsIgnoresUnknownApexFields() {
        JSONParser parser = JSON.createParser('{"title":"Spring","unknown":"skip","note":"Hold"}');
        parser.nextToken();
        JsonParserOrder restored = (JsonParserOrder) parser.readValueAs(JsonParserOrder.class);
        Assert.areEqual('Spring', restored.title, 'lenient title');
        Assert.areEqual('Hold', restored.note, 'lenient note');
        Assert.areEqual(JSONToken.END_OBJECT, parser.getCurrentToken(), 'lenient read ends on object');
    }

    @IsTest
    static void readValueAsAllowsMissingApexFields() {
        JSONParser parser = JSON.createParser('{"title":"Spring"}');
        parser.nextToken();
        JsonParserOrder restored = (JsonParserOrder) parser.readValueAs(JsonParserOrder.class);
        Assert.areEqual('Spring', restored.title, 'partial title');
        Assert.areEqual(null, restored.note, 'missing field stays null');
    }

    @IsTest
    static void readValueAsReadsNestedObjectsListsAndSObjects() {
        String payload =
            '{"title":"Spring","featured":{"sku":"DESK","quantity":2},' +
            '"lines":[{"sku":"DESK","quantity":2},{"sku":"CHAIR","quantity":4}],' +
            '"acct":{"attributes":{"type":"Account"},"Name":"Parser Co"}}';
        JSONParser parser = JSON.createParser(payload);
        parser.nextToken();
        JsonParserOrder restored = (JsonParserOrder) parser.readValueAs(JsonParserOrder.class);
        Assert.areEqual('Spring', restored.title, 'nested title');
        Assert.areEqual('DESK', restored.featured.sku, 'nested class');
        Assert.areEqual(2, restored.lines.size(), 'nested list size');
        Assert.areEqual('CHAIR', restored.lines[1].sku, 'nested list item');
        Assert.areEqual('Parser Co', restored.acct.Name, 'nested sobject');
    }

    @IsTest
    static void readValueAsReadsSiblingObjectsInAnArray() {
        String payload =
            '{"people":[' +
                '{"name":"Ada","phone":"111"},' +
                '{"name":"Grace","phone":"222"}' +
            ']}';
        JSONParser parser = JSON.createParser(payload);
        List<String> names = new List<String>();
        while (parser.nextToken() != null) {
            if (parser.getCurrentToken() == JSONToken.START_ARRAY) {
                while (parser.nextToken() != null) {
                    if (parser.getCurrentToken() == JSONToken.START_OBJECT) {
                        JsonParserPerson person = (JsonParserPerson) parser.readValueAs(JsonParserPerson.class);
                        names.add(person.name);
                        Assert.areEqual(JSONToken.END_OBJECT, parser.getCurrentToken(), 'array item ends on object');
                    }
                    if (parser.getCurrentToken() == JSONToken.END_ARRAY) {
                        break;
                    }
                }
            }
        }
        Assert.areEqual(2, names.size(), 'both people were read');
        Assert.areEqual('Ada', names[0], 'first sibling');
        Assert.areEqual('Grace', names[1], 'second sibling');
    }

    @IsTest
    static void readValueAsReadsCurrentScalar() {
        JSONParser parser = JSON.createParser('{"label":"Summer"}');
        parser.nextToken();
        parser.nextToken();
        parser.nextToken();
        String label = (String) parser.readValueAs(String.class);
        Assert.areEqual('Summer', label, 'scalar string');
        Assert.areEqual(JSONToken.VALUE_STRING, parser.getCurrentToken(), 'scalar read stays on the value');
        Assert.areEqual(JSONToken.END_OBJECT, parser.nextToken(), 'next token after the scalar');
    }

    @IsTest
    static void readValueAsReadsFromAFieldName() {
        JSONParser parser = JSON.createParser('{"person":{"name":"John Smith","phone":"555-1212"}}');
        parser.nextToken();
        parser.nextToken();
        JsonParserPerson obj = (JsonParserPerson) parser.readValueAs(JsonParserPerson.class);
        Assert.areEqual('John Smith', obj.name, 'field name advances to the nested object');
        Assert.areEqual(JSONToken.END_OBJECT, parser.getCurrentToken(), 'nested object end after field-name read');
    }

    @IsTest
    static void readValueAsIgnoresUnknownSObjectFields() {
        JSONParser parser = JSON.createParser('{"Name":"Lenient Co","NotAColumn":"skip"}');
        parser.nextToken();
        Account restored = (Account) parser.readValueAs(Account.class);
        Assert.areEqual('Lenient Co', restored.Name, 'lenient sobject name');
    }

    @IsTest
    static void readValueAsStrictReadsKnownApexFields() {
        JSONParser parser = JSON.createParser('{"title":"Spring","note":"Hold"}');
        parser.nextToken();
        JsonParserOrder restored = (JsonParserOrder) parser.readValueAsStrict(JsonParserOrder.class);
        Assert.areEqual('Spring', restored.title, 'strict title');
        Assert.areEqual('Hold', restored.note, 'strict note');
        Assert.areEqual(JSONToken.END_OBJECT, parser.getCurrentToken(), 'strict read ends on object');
    }

    @IsTest
    static void readValueAsStrictAllowsMissingApexFields() {
        JSONParser parser = JSON.createParser('{"title":"Spring"}');
        parser.nextToken();
        JsonParserOrder restored = (JsonParserOrder) parser.readValueAsStrict(JsonParserOrder.class);
        Assert.areEqual('Spring', restored.title, 'strict partial title');
        Assert.areEqual(null, restored.note, 'strict missing field stays null');
    }

    @IsTest
    static void readValueAsStrictRejectsUnknownApexFields() {
        JSONParser parser = JSON.createParser('{"title":"Spring","unknown":"nope"}');
        parser.nextToken();
        Boolean thrown = false;
        try {
            parser.readValueAsStrict(JsonParserOrder.class);
        } catch (JSONException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('Unknown field'), 'unknown Apex field message');
            Assert.isTrue(error.getMessage().contains('unknown'), 'unknown Apex field name');
        }
        Assert.isTrue(thrown, 'strict parser read throws for unknown Apex field');
    }

    @IsTest
    static void readValueAsStrictRejectsNestedUnknownApexFields() {
        JSONParser parser = JSON.createParser(
            '{"title":"Spring","featured":{"sku":"DESK","quantity":2,"color":"oak"}}'
        );
        parser.nextToken();
        Boolean thrown = false;
        try {
            parser.readValueAsStrict(JsonParserOrder.class);
        } catch (JSONException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('color'), 'nested unknown field name');
        }
        Assert.isTrue(thrown, 'strict parser read throws for nested unknown Apex field');
    }

    @IsTest
    static void readValueAsStrictRejectsUnknownFieldsInLists() {
        JSONParser parser = JSON.createParser(
            '{"title":"Spring","lines":[{"sku":"DESK","quantity":2,"extra":true}]}'
        );
        parser.nextToken();
        Boolean thrown = false;
        try {
            parser.readValueAsStrict(JsonParserOrder.class);
        } catch (JSONException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('extra'), 'list item unknown field');
        }
        Assert.isTrue(thrown, 'strict parser read throws for unknown list item field');
    }

    @IsTest
    static void readValueAsStrictReadsSObjectFields() {
        JSONParser parser = JSON.createParser('{"attributes":{"type":"Account"},"Name":"Strict Co"}');
        parser.nextToken();
        Account restored = (Account) parser.readValueAsStrict(Account.class);
        Assert.areEqual('Strict Co', restored.Name, 'strict sobject name');
    }

    @IsTest
    static void readValueAsStrictRejectsUnknownSObjectFields() {
        JSONParser parser = JSON.createParser('{"Name":"Strict Co","NotAColumn":"nope"}');
        parser.nextToken();
        Boolean thrown = false;
        try {
            parser.readValueAsStrict(Account.class);
        } catch (JSONException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('No such column'), 'unknown sobject column message');
            Assert.isTrue(error.getMessage().contains('NotAColumn'), 'unknown sobject column name');
        }
        Assert.isTrue(thrown, 'strict parser read throws for unknown sobject field');
    }

    @IsTest
    static void readValueAsStrictFollowsDocumentedPersonWalk() {
        String jsonContent =
            '{"person":{' +
                '"name":"John Smith",' +
                '"phone":"555-1212"}}';
        JSONParser parser = JSON.createParser(jsonContent);
        parser.nextToken();
        parser.nextToken();
        parser.nextToken();
        JsonParserPerson obj = (JsonParserPerson) parser.readValueAsStrict(JsonParserPerson.class);
        Assert.areEqual('John Smith', obj.name, 'strict person name');
        Assert.areEqual('555-1212', obj.phone, 'strict person phone');
    }
}
