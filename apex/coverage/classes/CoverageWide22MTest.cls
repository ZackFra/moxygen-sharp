@IsTest
private class CoverageWide22MTest {
    class Hidden { public String label = 'x'; }

    static Account acct() {
        return new Account(Name = ' Hello ', NumberOfEmployees = 7, AnnualRevenue = 1000, Industry = 'Banking');
    }

    static String ev(FormulaEval.FormulaReturnType kind, String text) {
        try {
            return String.valueOf(Formula.builder().withType(Account.SObjectType).withReturnType(kind).withFormula(text).build().evaluate(acct()));
        } catch (Exception e) {
            return e.getTypeName() + ': ' + e.getMessage();
        }
    }

    static String str(String text) { return ev(FormulaEval.FormulaReturnType.STRING, text); }
    static String num(String text) { return ev(FormulaEval.FormulaReturnType.DECIMAL, text); }
    static String flag(String text) { return ev(FormulaEval.FormulaReturnType.BOOLEAN, text); }

    @IsTest static void textFunctions() {
        Assert.areEqual(' HELLO ', str('UPPER(Name)'));
        Assert.areEqual('a b', str('"a" & BR() & "b"'));
        Assert.areEqual('Hello World-Wide', str('INITCAP("hello wORLD-wide")'));
        Assert.areEqual('cba', str('REVERSE("abc")'));
        Assert.areEqual('a7.0', str('CONCAT("a", NumberOfEmployees)'));
        Assert.areEqual('A', str('CHR(65)'));
        Assert.areEqual('a+b%26c', str('URLENCODE("a b&c")'));
        Assert.areEqual('&lt;b&gt;', str('HTMLENCODE("<b>")'));
        Assert.areEqual('USD 1,234.50', str('FORMATCURRENCY("USD", 1234.5)'));
        Assert.areEqual('_HL_ENCODED_http://x.com_HL_x_HL__blank_HL_', str('HYPERLINK("http://x.com", "x")'));
        Assert.areEqual('_IM1_i.png_IM2_alt_IM3_', str('IMAGE("i.png", "alt")'));
        Assert.areEqual('Banking', str('Industry'));
        Assert.areEqual('36', num('LEN(UUID())'));
    }

    @IsTest static void numbersKeepTheirScale() {
        Assert.areEqual('1.50', num('1.50'));
        Assert.areEqual('2.50', num('1.50 + 1'));
        Assert.areEqual('10.50', num('NumberOfEmployees * 1.5'));
        Assert.areEqual('1000.0', num('AnnualRevenue'));
        Assert.areEqual('4.0', num('SQRT(16)'));
        Assert.areEqual('3.14159265358979323846', num('PI()'));
        Assert.areEqual('-3.7', num('TRUNC(-3.789, 1)'));
        Assert.areEqual('1.0', num('COS(0)'));
        Assert.areEqual('1024.0', num('POWER(2, 10)'));
        Assert.areEqual('6', num('SUM(1, 2, 3)'));
        Assert.areEqual('1.5', num('AVG(1, 2)'));
        Assert.areEqual('65', num('ASCII("A")'));
        Assert.areEqual('0.333333333333333333333333333333333333333', str('TEXT(1/3)'));
    }

    @IsTest static void dateFunctions() {
        Assert.areEqual('1704067200', num('UNIXTIMESTAMP(DATE(2024, 1, 1))'));
        Assert.areEqual('2023-11-14 22:13:20', ev(FormulaEval.FormulaReturnType.DATETIME, 'FROMUNIXTIME(1700000000)'));
        Assert.areEqual('9', num('DATEDIFF(DATE(2024, 3, 1), DATE(2024, 3, 10))'));
        Assert.areEqual('2024-02-29 10:00:00', ev(FormulaEval.FormulaReturnType.DATETIME, 'ADDMONTHS(DATETIMEVALUE("2024-01-31 10:00:00"), 1)'));
        Assert.areEqual('2024-01-05 00:00:00', ev(FormulaEval.FormulaReturnType.DATE, 'DATEVALUE("2024-1-5")'));
        Assert.areEqual('System.HandledException: Invalid year for DATEVALUE function', ev(FormulaEval.FormulaReturnType.DATE, 'DATEVALUE("bad")'));
        Assert.areEqual('System.HandledException: Invalid time format: 13:45:10', ev(FormulaEval.FormulaReturnType.TIME, 'TIMEVALUE("13:45:10")'));
    }

    @IsTest static void comparisons() {
        Assert.areEqual('true', flag('"a" > "B"'));
        Assert.areEqual('false', flag('ISNUMBER(" 1")'));
        Assert.areEqual('true', flag('ISNUMBER("1e3")'));
        Assert.areEqual('true', flag('AND()'));
        Assert.areEqual('false', flag('OR()'));
        Assert.areEqual(null, flag('1 < NULL'));
    }

    @IsTest static void validationMessages() {
        String p = 'System.FormulaValidationException: ';
        Assert.areEqual(p + 'Unknown function foo. Check spelling.', str('foo(1)'));
        Assert.areEqual(p + 'Could not access the following field: Nope__c. Contact your administrator.', str('Nope__c'));
        Assert.areEqual(p + 'Field Nope does not exist. Check spelling.', str('Nope.Name'));
        Assert.areEqual(p + 'Field $User.Username does not exist. Check spelling.', str('$User.Username'));
        Assert.areEqual(p + 'Syntax error. Found \'end of formula\'', str('1+'));
        Assert.areEqual(p + 'Syntax error. Missing \')\'', str('(1'));
        Assert.areEqual(p + 'Syntax error. Extra \'2\'', str('1 2'));
        Assert.areEqual(p + 'Incorrect parameter type for operator \'&\'. Expected Text, received Number', str('"a" & 1'));
        Assert.areEqual(p + 'Incorrect parameter type for function \'TEXT()\'. Expected Number, Date, Date/Time, Picklist, received Boolean', str('TEXT(TRUE)'));
        Assert.areEqual(p + 'Incorrect number of parameters for function \'LEFT()\'. Expected 2, received 1', str('LEFT("a")'));
        Assert.areEqual(p + 'Formula result is data type (Text), incompatible with expected data type (Decimal).', num('"a"'));
        Assert.isTrue(str('"a" & Industry').startsWith(p + 'Field Industry is a picklist field.'));
    }

    @IsTest static void builderAndContext() {
        String message;
        try { Formula.builder().build(); } catch (IllegalArgumentException e) { message = e.getMessage(); }
        Assert.areEqual('build() can be called only after all three required methods: withFormula(), withReturnType() and withType() have been called', message);
        try { Formula.builder().withFormula(''); } catch (IllegalArgumentException e) { message = e.getMessage(); }
        Assert.areEqual('Formula text cannot be null or empty', message);
        FormulaEval.FormulaInstance f = Formula.builder().withType(Account.SObjectType).withReturnType(FormulaEval.FormulaReturnType.STRING).withFormula('Name').build();
        try { f.evaluate(null); } catch (IllegalArgumentException e) { message = e.getMessage(); }
        Assert.areEqual('evaluate method parameter cannot be null', message);
        Assert.areEqual(null, f.evaluate(new Contact()));
        try { Formula.builder().withType(Hidden.class).withReturnType(FormulaEval.FormulaReturnType.STRING).withFormula('label').build(); }
        catch (FormulaValidationException e) { message = e.getMessage(); }
        Assert.areEqual('context type must be global', message);
    }

    @IsTest static void templatesRenderEveryType() {
        Object text = Formula.builder().withType(Account.SObjectType).withReturnType(FormulaEval.FormulaReturnType.STRING).parseAsTemplate(true)
            .withFormula('n={!NumberOfEmployees} d={!DATE(2024,1,2)} b={!TRUE} e={!Fax}').build().evaluate(acct());
        Assert.areEqual('n=7.0 d=1/2/2024 b=true e=null', text);
    }
}
