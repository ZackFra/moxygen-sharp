@IsTest
private class CoverageJsonTextTest {
    @IsTest
    static void getTextReturnsDocumentedTokenText() {
        JSONParser parser = JSON.createParser('{"firstName":"John","active":true,"missing":null,"count":10}');
        Assert.areEqual(null, parser.getText(), 'no text before the first nextToken');
        Assert.areEqual(JSONToken.START_OBJECT, parser.nextToken(), 'object start');
        Assert.areEqual('{', parser.getText(), 'start object text');
        Assert.areEqual(JSONToken.FIELD_NAME, parser.nextToken(), 'first field');
        Assert.areEqual('firstName', parser.getText(), 'field name text');
        Assert.areEqual(JSONToken.VALUE_STRING, parser.nextToken(), 'string value');
        Assert.areEqual('John', parser.getText(), 'string text');
        Assert.areEqual(JSONToken.FIELD_NAME, parser.nextToken(), 'boolean field');
        Assert.areEqual(JSONToken.VALUE_TRUE, parser.nextToken(), 'boolean value');
        Assert.areEqual('true', parser.getText(), 'true text');
        Assert.areEqual(JSONToken.FIELD_NAME, parser.nextToken(), 'null field');
        Assert.areEqual(JSONToken.VALUE_NULL, parser.nextToken(), 'null value');
        Assert.areEqual('null', parser.getText(), 'null text');
        Assert.areEqual(JSONToken.FIELD_NAME, parser.nextToken(), 'count field');
        Assert.areEqual(JSONToken.VALUE_NUMBER_INT, parser.nextToken(), 'integer value');
        Assert.areEqual('10', parser.getText(), 'integer text');
        Assert.areEqual(JSONToken.END_OBJECT, parser.nextToken(), 'object end');
        Assert.areEqual('}', parser.getText(), 'end object text');
        Assert.areEqual(null, parser.nextToken(), 'parser is exhausted');
        Assert.areEqual(null, parser.getText(), 'no text after the input is exhausted');
    }

    @IsTest
    static void getTextReturnsArrayDelimiters() {
        JSONParser parser = JSON.createParser('["a",false]');
        Assert.areEqual(JSONToken.START_ARRAY, parser.nextToken(), 'array start');
        Assert.areEqual('[', parser.getText(), 'start array text');
        Assert.areEqual(JSONToken.VALUE_STRING, parser.nextToken(), 'first array value');
        Assert.areEqual('a', parser.getText(), 'array string text');
        Assert.areEqual(JSONToken.VALUE_FALSE, parser.nextToken(), 'second array value');
        Assert.areEqual('false', parser.getText(), 'false text');
        Assert.areEqual(JSONToken.END_ARRAY, parser.nextToken(), 'array end');
        Assert.areEqual(']', parser.getText(), 'end array text');
    }

    @IsTest
    static void getCurrentNameFollowsObjectFields() {
        JSONParser parser = JSON.createParser('{"firstName":"John","person":{"phone":"555-1212"}}');
        Assert.areEqual(JSONToken.START_OBJECT, parser.nextToken(), 'root start');
        Assert.areEqual(null, parser.getCurrentName(), 'root object has no field name');
        Assert.areEqual(JSONToken.FIELD_NAME, parser.nextToken(), 'firstName field');
        Assert.areEqual(parser.getText(), parser.getCurrentName(), 'field name matches getText');
        Assert.areEqual('firstName', parser.getCurrentName(), 'field name token');
        Assert.areEqual(JSONToken.VALUE_STRING, parser.nextValue(), 'firstName value');
        Assert.areEqual('firstName', parser.getCurrentName(), 'object value keeps the field name');
        Assert.areEqual(JSONToken.START_OBJECT, parser.nextValue(), 'nested object start');
        Assert.areEqual('person', parser.getCurrentName(), 'nested object keeps the field name');
        Assert.areEqual(JSONToken.FIELD_NAME, parser.nextToken(), 'phone field');
        Assert.areEqual('phone', parser.getCurrentName(), 'nested field name');
        Assert.areEqual(JSONToken.VALUE_STRING, parser.nextToken(), 'phone value');
        Assert.areEqual('phone', parser.getCurrentName(), 'nested object value keeps the field name');
        Assert.areEqual(JSONToken.END_OBJECT, parser.nextToken(), 'nested object end');
        Assert.areEqual('person', parser.getCurrentName(), 'nested object end keeps the field name');
        Assert.areEqual(JSONToken.END_OBJECT, parser.nextToken(), 'root end');
        Assert.areEqual(null, parser.getCurrentName(), 'root object end has no field name');
    }

    @IsTest
    static void getCurrentNameIsNullForArrayAndRootValues() {
        JSONParser rootString = JSON.createParser('"solo"');
        Assert.areEqual(JSONToken.VALUE_STRING, rootString.nextToken(), 'root string');
        Assert.areEqual(null, rootString.getCurrentName(), 'root value has no field name');

        JSONParser rootArray = JSON.createParser('["a","b"]');
        Assert.areEqual(JSONToken.START_ARRAY, rootArray.nextToken(), 'root array start');
        Assert.areEqual(null, rootArray.getCurrentName(), 'root array has no field name');
        Assert.areEqual(JSONToken.VALUE_STRING, rootArray.nextToken(), 'root array value');
        Assert.areEqual(null, rootArray.getCurrentName(), 'array value has no field name');
        Assert.areEqual(JSONToken.VALUE_STRING, rootArray.nextToken(), 'second root array value');
        Assert.areEqual(null, rootArray.getCurrentName(), 'later array value has no field name');
        Assert.areEqual(JSONToken.END_ARRAY, rootArray.nextToken(), 'root array end');
        Assert.areEqual(null, rootArray.getCurrentName(), 'root array end has no field name');

        JSONParser namedArray = JSON.createParser('{"tags":["red","blue"],"items":[{"sku":"DESK"}]}');
        namedArray.nextToken();
        Assert.areEqual(JSONToken.START_ARRAY, namedArray.nextValue(), 'named array start');
        Assert.areEqual('tags', namedArray.getCurrentName(), 'named array start keeps the field name');
        Assert.areEqual(JSONToken.VALUE_STRING, namedArray.nextToken(), 'named array value');
        Assert.areEqual(null, namedArray.getCurrentName(), 'named array value has no field name');
        Assert.areEqual(JSONToken.VALUE_STRING, namedArray.nextToken(), 'second named array value');
        Assert.areEqual(null, namedArray.getCurrentName(), 'later named array value has no field name');
        Assert.areEqual(JSONToken.END_ARRAY, namedArray.nextToken(), 'named array end');
        Assert.areEqual('tags', namedArray.getCurrentName(), 'named array end keeps the field name');
        Assert.areEqual(JSONToken.START_ARRAY, namedArray.nextValue(), 'object array start');
        Assert.areEqual(JSONToken.START_OBJECT, namedArray.nextToken(), 'array object start');
        Assert.areEqual(null, namedArray.getCurrentName(), 'array object has no field name');
        Assert.areEqual(JSONToken.VALUE_STRING, namedArray.nextValue(), 'array object field value');
        Assert.areEqual('sku', namedArray.getCurrentName(), 'object inside an array still has a field name');
        Assert.areEqual(JSONToken.END_OBJECT, namedArray.nextToken(), 'array object end');
        Assert.areEqual(null, namedArray.getCurrentName(), 'array object end has no field name');
    }

    @IsTest
    static void createParserRejectsInvalidJson() {
        assertInvalidJson('{', 'truncated object');
        assertInvalidJson('{"label":"Summer"', 'unterminated object');
        assertInvalidJson('not-json', 'bare word');
        assertInvalidJson('{"label":}', 'missing value');
        assertInvalidJson('', 'empty input');
    }

    static void assertInvalidJson(String payload, String reason) {
        Boolean thrown = false;
        try {
            JSONParser parser = JSON.createParser(payload);
            while (parser.nextToken() != null) {
            }
        } catch (JSONException error) {
            thrown = true;
        }
        Assert.isTrue(thrown, 'invalid JSON throws JSONException for ' + reason);
    }
}
