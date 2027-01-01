@IsTest
private class CoverageJsonGeneratorTest {
    public class Sample {
        String str;

        public Sample(String s) {
            str = s;
        }
    }

    @IsTest
    static void prettyGeneratorMatchesDocumentedSample() {
        JSONGenerator gen = JSON.createGenerator(true);
        List<Integer> intlist = new List<Integer>();
        intlist.add(1);
        intlist.add(2);
        intlist.add(3);
        Sample x = new Sample('X');

        gen.writeStartObject();
        gen.writeNumberField('abc', 1.21);
        gen.writeStringField('def', 'xyz');
        gen.writeFieldName('ghi');
        gen.writeStartObject();
        gen.writeObjectField('aaa', intlist);
        gen.writeEndObject();
        gen.writeFieldName('Object A');
        gen.writeObject(x);
        gen.writeEndObject();

        String pretty = gen.getAsString();
        Assert.areEqual(
            '{\n' +
            '  "abc" : 1.21,\n' +
            '  "def" : "xyz",\n' +
            '  "ghi" : {\n' +
            '    "aaa" : [ 1, 2, 3 ]\n' +
            '  },\n' +
            '  "Object A" : {\n' +
            '    "str" : "X"\n' +
            '  }\n' +
            '}',
            pretty,
            'pretty json generator sample'
        );
        Assert.isTrue(gen.isClosed(), 'getAsString closes the generator');
    }

    @IsTest
    static void compactGeneratorWritesNestedValuesAndFields() {
        JSONGenerator gen = JSON.createGenerator(false);
        gen.writeStartObject();
        gen.writeStringField('name', 'Acme');
        gen.writeBooleanField('active', true);
        gen.writeNumberField('count', 3);
        gen.writeNullField('missing');
        gen.writeDateField('opened', Date.newInstance(2024, 1, 15));
        gen.writeDateTimeField('stamped', Datetime.newInstanceGmt(2024, 1, 15, 8, 30, 0));
        gen.writeTimeField('clock', Time.newInstance(8, 30, 0, 0));
        gen.writeFieldName('items');
        gen.writeStartArray();
        gen.writeString('a');
        gen.writeBoolean(false);
        gen.writeNumber(2);
        gen.writeNull();
        gen.writeEndArray();
        gen.writeEndObject();
        gen.close();

        Map<String, Object> decoded = (Map<String, Object>) JSON.deserializeUntyped(gen.getAsString());
        Assert.areEqual('Acme', decoded.get('name'), 'string field');
        Assert.areEqual(true, decoded.get('active'), 'boolean field');
        Assert.areEqual(3, decoded.get('count'), 'number field');
        Assert.areEqual(null, decoded.get('missing'), 'null field');
        Assert.areEqual('2024-01-15', decoded.get('opened'), 'date field');
        Assert.areEqual('2024-01-15T08:30:00.000Z', decoded.get('stamped'), 'datetime field');
        Assert.areEqual('08:30:00.000Z', decoded.get('clock'), 'time field');
        Assert.isTrue(gen.getAsString().contains('"items":["a",false,2,null]'), 'array values');
        Assert.isTrue(gen.isClosed(), 'close marks generator closed');
        Assert.isFalse(gen.getAsString().contains(' '), 'compact json has no spaces');
    }

    @IsTest
    static void writeObjectRoundTripsSObjectAttributes() {
        Account acct = new Account(Name = 'Generator Co');
        JSONGenerator gen = JSON.createGenerator(false);
        gen.writeObject(acct);
        Map<String, Object> result = (Map<String, Object>) JSON.deserializeUntyped(gen.getAsString());
        Map<String, Object> attributes = (Map<String, Object>) result.get('attributes');
        Assert.areEqual('Account', attributes.get('type'), 'sobject type');
        Assert.areEqual('Generator Co', result.get('Name'), 'sobject name');
    }
}
