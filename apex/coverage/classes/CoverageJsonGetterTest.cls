@IsTest
private class CoverageJsonGetterTest {
    public class JsonGetterLine {
        public Decimal UnitPrice;
        public Decimal Quantity;
        public String ProductName;

        public JsonGetterLine() {
        }
    }

    public class JsonGetterInvoice {
        public Decimal totalPrice;
        public Datetime statementDate;
        public Long invoiceNumber;
        public List<JsonGetterLine> lineItems;
    }

    @IsTest
    static void nextValueFollowsDocumentedScalarWalk() {
        JSONParser parser = JSON.createParser('{"isActive":true}');
        Assert.areEqual(JSONToken.START_OBJECT, parser.nextToken(), 'start object');
        Assert.areEqual(JSONToken.VALUE_TRUE, parser.nextValue(), 'nextValue skips the field name');
        Assert.areEqual(true, parser.getBooleanValue(), 'boolean value');
        Assert.areEqual('isActive', parser.getCurrentName(), 'field name stays available');
        Assert.areEqual(JSONToken.END_OBJECT, parser.nextValue(), 'end object is a value token');
        Assert.areEqual(null, parser.nextValue(), 'nextValue is exhausted');
    }

    @IsTest
    static void nextValueAdvancesToNestedObjectAndArrayStarts() {
        JSONParser parser = JSON.createParser(
            '{"person":{"name":"John Smith"},"tags":["a","b"]}'
        );
        parser.nextToken();
        Assert.areEqual(JSONToken.START_OBJECT, parser.nextValue(), 'nested object start');
        Assert.areEqual('person', parser.getCurrentName(), 'nested object field');
        parser.skipChildren();
        Assert.areEqual(JSONToken.END_OBJECT, parser.getCurrentToken(), 'skipChildren lands on object end');
        Assert.areEqual(JSONToken.START_ARRAY, parser.nextValue(), 'array start is a value token');
        Assert.areEqual('tags', parser.getCurrentName(), 'array field');
        parser.skipChildren();
        Assert.areEqual(JSONToken.END_ARRAY, parser.getCurrentToken(), 'skipChildren lands on array end');
        Assert.areEqual(JSONToken.END_OBJECT, parser.nextValue(), 'wrapper end');
    }

    @IsTest
    static void typedGettersReadDocumentedSalesforceSamples() {
        JSONParser dates = JSON.createParser('{"dateOfBirth":"2011-03-22"}');
        dates.nextToken();
        dates.nextValue();
        Assert.areEqual(Date.newInstance(2011, 3, 22), dates.getDateValue(), 'date of birth');

        JSONParser stamps = JSON.createParser('{"transactionDate":"2011-03-22T13:01:23"}');
        stamps.nextToken();
        stamps.nextValue();
        Assert.areEqual(
            Datetime.newInstanceGmt(2011, 3, 22, 13, 1, 23),
            stamps.getDatetimeValue(),
            'transaction datetime'
        );

        JSONParser times = JSON.createParser('{"arrivalTime":"18:05"}');
        times.nextToken();
        times.nextValue();
        Time arrival = times.getTimeValue();
        Assert.areEqual(18, arrival.hour(), 'arrival hour');
        Assert.areEqual(5, arrival.minute(), 'arrival minute');
        Assert.areEqual(0, arrival.second(), 'arrival second');

        JSONParser ids = JSON.createParser('{"recordId":"001R0000002nO6H"}');
        ids.nextToken();
        ids.nextValue();
        Assert.areEqual(ID.valueOf('001R0000002nO6H'), ids.getIdValue(), 'record id');

        JSONParser doubles = JSON.createParser('{"GPA":3.8}');
        doubles.nextToken();
        doubles.nextValue();
        Assert.areEqual(JSONToken.VALUE_NUMBER_FLOAT, doubles.getCurrentToken(), 'gpa token');
        Assert.areEqual(3.8, doubles.getDoubleValue(), 'gpa double');

        JSONParser longs = JSON.createParser('{"recordCount":2097531021}');
        longs.nextToken();
        longs.nextValue();
        Assert.areEqual(JSONToken.VALUE_NUMBER_INT, longs.getCurrentToken(), 'count token');
        Assert.areEqual(2097531021L, longs.getLongValue(), 'record count long');

        JSONParser blobs = JSON.createParser('{"payload":"SGVsbG8="}');
        blobs.nextToken();
        blobs.nextValue();
        Assert.areEqual('Hello', blobs.getBlobValue().toString(), 'blob payload');
    }

    @IsTest
    static void skipChildrenSkipsNestedInvoiceObjects() {
        String jsonStr =
            '{"invoiceList":[' +
            '{"totalPrice":5.5,"statementDate":"2011-10-04T16:58:54.858Z","lineItems":[' +
                '{"UnitPrice":1.0,"Quantity":5.0,"ProductName":"Pencil"},' +
                '{"UnitPrice":0.5,"Quantity":1.0,"ProductName":"Eraser"}],' +
                    '"invoiceNumber":1},' +
            '{"totalPrice":11.5,"statementDate":"2011-10-04T16:58:54.858Z","lineItems":[' +
                '{"UnitPrice":6.0,"Quantity":1.0,"ProductName":"Notebook"},' +
                '{"UnitPrice":2.5,"Quantity":1.0,"ProductName":"Ruler"},' +
                '{"UnitPrice":1.5,"Quantity":2.0,"ProductName":"Pen"}],"invoiceNumber":2}' +
            ']}';
        JSONParser parser = JSON.createParser(jsonStr);
        List<Long> numbers = new List<Long>();
        while (parser.nextToken() != null) {
            if (parser.getCurrentToken() == JSONToken.START_ARRAY) {
                while (parser.nextToken() != null) {
                    if (parser.getCurrentToken() == JSONToken.START_OBJECT) {
                        JsonGetterInvoice inv = (JsonGetterInvoice) parser.readValueAs(JsonGetterInvoice.class);
                        numbers.add(inv.invoiceNumber);
                        Assert.areEqual(JSONToken.END_OBJECT, parser.getCurrentToken(), 'readValueAs sits on object end');
                        parser.skipChildren();
                        Assert.areEqual(JSONToken.END_OBJECT, parser.getCurrentToken(), 'skipChildren is a no-op on object end');
                    }
                    if (parser.getCurrentToken() == JSONToken.END_ARRAY) {
                        break;
                    }
                }
            }
        }
        Assert.areEqual(2, numbers.size(), 'both invoices were read');
        Assert.areEqual(1L, numbers[0], 'first invoice');
        Assert.areEqual(2L, numbers[1], 'second invoice');
    }

    @IsTest
    static void skipChildrenJumpsOverCurrentObjectChildren() {
        JSONParser parser = JSON.createParser(
            '{"invoiceList":[{"invoiceNumber":1,"lineItems":[{"ProductName":"Pencil"}]},{"invoiceNumber":2}]}'
        );
        parser.nextToken();
        parser.nextValue();
        Assert.areEqual(JSONToken.START_ARRAY, parser.getCurrentToken(), 'invoice array');
        parser.nextToken();
        Assert.areEqual(JSONToken.START_OBJECT, parser.getCurrentToken(), 'first invoice start');
        parser.skipChildren();
        Assert.areEqual(JSONToken.END_OBJECT, parser.getCurrentToken(), 'first invoice skipped');
        Assert.areEqual(JSONToken.START_OBJECT, parser.nextToken(), 'second invoice start');
        Assert.areEqual(JSONToken.VALUE_NUMBER_INT, parser.nextValue(), 'second invoice number token');
        Assert.areEqual(2, parser.getIntegerValue(), 'second invoice number');
    }

    @IsTest
    static void clearCurrentTokenExposesLastClearedToken() {
        JSONParser parser = JSON.createParser('{"isActive":true}');
        parser.nextToken();
        parser.nextValue();
        Assert.isTrue(parser.hasCurrentToken(), 'boolean token is current');
        parser.clearCurrentToken();
        Assert.isFalse(parser.hasCurrentToken(), 'cleared token is gone');
        Assert.areEqual(JSONToken.NOT_AVAILABLE, parser.getCurrentToken(), 'cleared current token');
        Assert.areEqual(null, parser.getText(), 'cleared text');
        Assert.areEqual(JSONToken.VALUE_TRUE, parser.getLastClearedToken(), 'last cleared token');
        Assert.areEqual(JSONToken.END_OBJECT, parser.nextToken(), 'next token after clear');
        Assert.isTrue(parser.hasCurrentToken(), 'parser recovered after clear');
        Assert.areEqual(JSONToken.VALUE_TRUE, parser.getLastClearedToken(), 'last cleared token stays');
    }

    @IsTest
    static void datetimeGetterAcceptsSalesforceJsonStamp() {
        JSONParser parser = JSON.createParser('{"statementDate":"2011-10-04T16:58:54.858Z"}');
        parser.nextToken();
        parser.nextValue();
        Datetime stamped = parser.getDatetimeValue();
        Assert.areEqual(2011, stamped.yearGmt(), 'stamp year');
        Assert.areEqual(10, stamped.monthGmt(), 'stamp month');
        Assert.areEqual(4, stamped.dayGmt(), 'stamp day');
        Assert.areEqual(16, stamped.hourGmt(), 'stamp hour');
        Assert.areEqual(58, stamped.minuteGmt(), 'stamp minute');
        Assert.areEqual(54, stamped.secondGmt(), 'stamp second');
        Assert.areEqual(858, stamped.millisecondGmt(), 'stamp millisecond');
    }
}
