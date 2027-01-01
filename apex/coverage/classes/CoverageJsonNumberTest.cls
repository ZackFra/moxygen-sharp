@IsTest
private class CoverageJsonNumberTest {
    @IsTest
    static void getTextKeepsOriginalNumberText() {
        JSONParser parser = JSON.createParser('[1e2,1.0,2.50,-12e-3,10]');
        Assert.areEqual(JSONToken.START_ARRAY, parser.nextToken(), 'array start');

        Assert.areEqual(JSONToken.VALUE_NUMBER_FLOAT, parser.nextToken(), 'scientific notation is a float');
        Assert.areEqual('1e2', parser.getText(), 'scientific notation keeps original text');
        Assert.areEqual(100, parser.getDecimalValue(), 'scientific notation decimal value');
        Assert.areEqual(100, parser.getDoubleValue(), 'scientific notation double value');

        Assert.areEqual(JSONToken.VALUE_NUMBER_FLOAT, parser.nextToken(), 'decimal point is a float');
        Assert.areEqual('1.0', parser.getText(), 'trailing zero keeps original text');
        Assert.areEqual(1.0, parser.getDecimalValue(), 'decimal point value');

        Assert.areEqual(JSONToken.VALUE_NUMBER_FLOAT, parser.nextToken(), 'scaled decimal is a float');
        Assert.areEqual('2.50', parser.getText(), 'scaled decimal keeps original text');
        Assert.areEqual(2.50, parser.getDecimalValue(), 'scaled decimal value');

        Assert.areEqual(JSONToken.VALUE_NUMBER_FLOAT, parser.nextToken(), 'negative exponent is a float');
        Assert.areEqual('-12e-3', parser.getText(), 'negative exponent keeps original text');
        Assert.areEqual(-0.012, parser.getDoubleValue(), 'negative exponent double value');

        Assert.areEqual(JSONToken.VALUE_NUMBER_INT, parser.nextToken(), 'plain integer stays an integer');
        Assert.areEqual('10', parser.getText(), 'plain integer text');
        Assert.areEqual(10, parser.getIntegerValue(), 'plain integer value');
    }

    @IsTest
    static void scientificIntegerGetterRejectsFloatToken() {
        JSONParser parser = JSON.createParser('1e2');
        Assert.areEqual(JSONToken.VALUE_NUMBER_FLOAT, parser.nextToken(), 'exponent token');
        try {
            parser.getIntegerValue();
            Assert.fail('integer getter rejects a float token');
        } catch (JSONException error) {
            Assert.isTrue(error.getMessage().contains('VALUE_NUMBER_INT'), 'integer getter names the expected token');
        }
    }
}
