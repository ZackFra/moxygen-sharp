@IsTest
private class CoverageJsonTokenTest {
    @IsTest
    static void getCurrentTokenIsNullWithoutACurrentToken() {
        JSONParser parser = JSON.createParser('{"isActive":true}');
        Assert.areEqual(null, parser.getCurrentToken(), 'no token before the first nextToken');
        Assert.isFalse(parser.hasCurrentToken(), 'parser has no current token yet');
        Assert.areEqual(JSONToken.START_OBJECT, parser.nextToken(), 'first token is the object start');
        Assert.areEqual(JSONToken.START_OBJECT, parser.getCurrentToken(), 'current token follows nextToken');
        while (parser.nextToken() != null) {
        }
        Assert.areEqual(null, parser.getCurrentToken(), 'no token after the input is exhausted');
        Assert.isFalse(parser.hasCurrentToken(), 'exhausted parser has no current token');
        Assert.areEqual(null, parser.nextToken(), 'nextToken stays null after the end');
        Assert.areEqual(null, parser.getCurrentToken(), 'getCurrentToken stays null after another nextToken');
    }

    @IsTest
    static void getCurrentTokenIsNullAfterClearCurrentToken() {
        JSONParser parser = JSON.createParser('{"isActive":true}');
        parser.nextToken();
        parser.nextValue();
        Assert.areEqual(JSONToken.VALUE_TRUE, parser.getCurrentToken(), 'boolean token is current');
        parser.clearCurrentToken();
        Assert.areEqual(null, parser.getCurrentToken(), 'cleared current token is null');
        Assert.isFalse(parser.hasCurrentToken(), 'cleared parser has no current token');
        Assert.areEqual(null, parser.getText(), 'cleared text is null');
        Assert.areEqual(JSONToken.VALUE_TRUE, parser.getLastClearedToken(), 'cleared token is remembered');
        Assert.areEqual(JSONToken.END_OBJECT, parser.nextToken(), 'parser recovers after clear');
        Assert.areEqual(JSONToken.END_OBJECT, parser.getCurrentToken(), 'current token is restored');
    }

    @IsTest
    static void nestedObjectsUseStartAndEndTokens() {
        JSONParser parser = JSON.createParser('{"person":{"name":"John Smith"}}');
        Assert.areEqual(JSONToken.START_OBJECT, parser.nextToken(), 'wrapper start');
        Assert.areNotEqual(JSONToken.VALUE_EMBEDDED_OBJECT, parser.getCurrentToken(), 'wrapper is not embedded');
        Assert.areEqual(JSONToken.FIELD_NAME, parser.nextToken(), 'person field');
        Assert.areEqual(JSONToken.START_OBJECT, parser.nextToken(), 'nested object start');
        Assert.areNotEqual(JSONToken.VALUE_EMBEDDED_OBJECT, parser.getCurrentToken(), 'nested object is not embedded');
        Assert.areEqual(JSONToken.FIELD_NAME, parser.nextToken(), 'name field');
        Assert.areEqual(JSONToken.VALUE_STRING, parser.nextToken(), 'name value');
        Assert.areEqual(JSONToken.END_OBJECT, parser.nextToken(), 'nested object end');
        Assert.areEqual(JSONToken.END_OBJECT, parser.nextToken(), 'wrapper end');
        Assert.areEqual(null, parser.nextToken(), 'nested object walk is exhausted');
        Assert.areEqual(null, parser.getCurrentToken(), 'no token after nested object walk');
    }

    @IsTest
    static void typedGettersReadMatchingDocumentedTokens() {
        JSONParser integers = JSON.createParser('{"recordCount":10}');
        integers.nextToken();
        integers.nextValue();
        Assert.areEqual(JSONToken.VALUE_NUMBER_INT, integers.getCurrentToken(), 'integer token');
        Assert.areEqual(10, integers.getIntegerValue(), 'integer getter');
        Assert.areEqual(10L, integers.getLongValue(), 'long getter on integer token');
        Assert.areEqual(10, integers.getDecimalValue(), 'decimal getter on integer token');

        JSONParser floats = JSON.createParser('{"GPA":3.8}');
        floats.nextToken();
        floats.nextValue();
        Assert.areEqual(JSONToken.VALUE_NUMBER_FLOAT, floats.getCurrentToken(), 'float token');
        Assert.areEqual(3.8, floats.getDoubleValue(), 'double getter');
        Assert.areEqual(3.8, floats.getDecimalValue(), 'decimal getter on float token');

        JSONParser flags = JSON.createParser('{"isActive":false}');
        flags.nextToken();
        flags.nextValue();
        Assert.areEqual(JSONToken.VALUE_FALSE, flags.getCurrentToken(), 'false token');
        Assert.areEqual(false, flags.getBooleanValue(), 'boolean getter');

        JSONParser strings = JSON.createParser('{"label":"Summer"}');
        strings.nextToken();
        strings.nextValue();
        Assert.areEqual('Summer', strings.getText(), 'string token text');
    }

    @IsTest
    static void integerGetterRejectsNonIntegerTokens() {
        assertThrowsInteger('{"GPA":3.8}', 'float token');
        assertThrowsInteger('{"label":"10"}', 'string token');
        assertThrowsInteger('{"isActive":true}', 'boolean token');
        JSONParser objects = JSON.createParser('{"person":{"name":"John"}}');
        objects.nextToken();
        Boolean thrown = false;
        try {
            objects.getIntegerValue();
        } catch (JSONException error) {
            thrown = true;
        }
        Assert.isTrue(thrown, 'integer getter rejects the start object token');
    }

    @IsTest
    static void longAndDoubleGettersRejectUndocumentedTokens() {
        JSONParser floats = JSON.createParser('{"GPA":3.8}');
        floats.nextToken();
        floats.nextValue();
        Boolean longThrown = false;
        try {
            floats.getLongValue();
        } catch (JSONException error) {
            longThrown = true;
        }
        Assert.isTrue(longThrown, 'long getter rejects a float token');

        JSONParser integers = JSON.createParser('{"recordCount":10}');
        integers.nextToken();
        integers.nextValue();
        Boolean doubleThrown = false;
        try {
            integers.getDoubleValue();
        } catch (JSONException error) {
            doubleThrown = true;
        }
        Assert.isTrue(doubleThrown, 'double getter rejects an integer token');
    }

    @IsTest
    static void decimalGetterRejectsNonNumericTokens() {
        JSONParser parser = JSON.createParser('{"label":"3.8"}');
        parser.nextToken();
        parser.nextValue();
        Boolean thrown = false;
        try {
            parser.getDecimalValue();
        } catch (JSONException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('not numeric'), 'decimal type mismatch message');
        }
        Assert.isTrue(thrown, 'decimal getter rejects a string token');
    }

    @IsTest
    static void booleanGetterRejectsNonBooleanTokens() {
        JSONParser parser = JSON.createParser('{"isActive":"true"}');
        parser.nextToken();
        parser.nextValue();
        Boolean thrown = false;
        try {
            parser.getBooleanValue();
        } catch (JSONException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('not of boolean type'), 'boolean type mismatch message');
        }
        Assert.isTrue(thrown, 'boolean getter rejects a string token');
    }

    @IsTest
    static void stringTypedGettersRejectNonStringTokens() {
        JSONParser parser = JSON.createParser('{"recordCount":10}');
        parser.nextToken();
        parser.nextValue();
        assertThrowsStringGetter(parser, 'integer token');
    }

    @IsTest
    static void typedGettersRejectAMissingCurrentToken() {
        JSONParser parser = JSON.createParser('{"recordCount":10}');
        Boolean integerThrown = false;
        try {
            parser.getIntegerValue();
        } catch (JSONException error) {
            integerThrown = true;
        }
        Assert.isTrue(integerThrown, 'integer getter needs a current token');

        parser.nextToken();
        parser.nextValue();
        parser.clearCurrentToken();
        Boolean booleanThrown = false;
        try {
            parser.getBooleanValue();
        } catch (JSONException error) {
            booleanThrown = true;
        }
        Assert.isTrue(booleanThrown, 'boolean getter needs a current token');
    }

    static void assertThrowsInteger(String payload, String reason) {
        JSONParser parser = JSON.createParser(payload);
        parser.nextToken();
        parser.nextValue();
        Boolean thrown = false;
        try {
            parser.getIntegerValue();
        } catch (JSONException error) {
            thrown = true;
        }
        Assert.isTrue(thrown, 'integer getter rejects a ' + reason);
    }

    static void assertThrowsStringGetter(JSONParser parser, String reason) {
        Boolean dateThrown = false;
        try {
            parser.getDateValue();
        } catch (JSONException error) {
            dateThrown = true;
        }
        Assert.isTrue(dateThrown, 'date getter rejects a ' + reason);

        Boolean datetimeThrown = false;
        try {
            parser.getDatetimeValue();
        } catch (JSONException error) {
            datetimeThrown = true;
        }
        Assert.isTrue(datetimeThrown, 'datetime getter rejects a ' + reason);

        Boolean timeThrown = false;
        try {
            parser.getTimeValue();
        } catch (JSONException error) {
            timeThrown = true;
        }
        Assert.isTrue(timeThrown, 'time getter rejects a ' + reason);

        Boolean idThrown = false;
        try {
            parser.getIdValue();
        } catch (JSONException error) {
            idThrown = true;
        }
        Assert.isTrue(idThrown, 'id getter rejects a ' + reason);

        Boolean blobThrown = false;
        try {
            parser.getBlobValue();
        } catch (JSONException error) {
            blobThrown = true;
        }
        Assert.isTrue(blobThrown, 'blob getter rejects a ' + reason);
    }
}
