@IsTest
private class CoverageWide8CTest {
    public class Job implements Queueable {
        public void execute(QueueableContext c) { insert new Account(Name = 'FromSetup'); }
    }

    @TestSetup static void setup() {
        System.enqueueJob(new Job());
    }

    static String ch(Integer code) { return String.fromCharArray(new List<Integer>{ code }); }

    static Object eval(String formula) {
        return Formula.builder().withType(Account.SObjectType).withReturnType(FormulaEval.FormulaReturnType.DECIMAL)
            .withFormula(formula).build().evaluate(new Account(NumberOfEmployees = 0));
    }

    @IsTest static void setupJobsFinishBeforeTests() {
        System.assertEquals(1, [SELECT COUNT() FROM Account WHERE Name LIKE 'FromSetup%']);
    }

    @IsTest static void unicodeFoldingCoversVariants() {
        String finalSigma = ch(962), sigma = ch(963);
        System.assert(Pattern.matches('(?iu)' + sigma, finalSigma));
        System.assert(Pattern.matches('(?iu)\\x{3C3}', finalSigma));
        System.assert(Pattern.matches('(?iu)[\\u03B1-\\u03C9]', finalSigma));
        System.assert(Pattern.matches('(?i)(?u)' + sigma + '+', finalSigma + sigma));
        System.assert(!Pattern.matches('(?iu)[^' + sigma + ']', finalSigma));
        System.assert(!Pattern.matches('(?iu:x)?' + sigma, finalSigma));
        System.assert(Pattern.matches('(?iu)' + ch(181), ch(956)));
    }

    @IsTest static void parserReportsDepthLazily() {
        JSONParser p = JSON.createParser('['.repeat(2000) + ']'.repeat(2000));
        for (Integer i = 0; i < 1000; i++) System.assertEquals(JSONToken.START_ARRAY, p.nextToken());
        try { p.nextToken(); System.assert(false); }
        catch (JSONException e) { System.assert(e.getMessage().startsWith('Depth (1001) exceeds the maximum allowed nesting depth (1000)')); }
    }

    @IsTest static void cubeRootsAreExact() {
        for (Integer i = 1; i <= 60; i++) System.assert(Math.cbrt(i * i * i) == i, String.valueOf(i));
        System.assert(Math.cbrt(-27) == -3);
        System.assertEquals('1.2599210498948732', String.valueOf(Math.cbrt(2)));
        System.assertEquals('2.154434690031884', String.valueOf(Math.cbrt(10)));
    }

    @IsTest static void doubleParsingFollowsJava() {
        for (String bad : new List<String>{ '1,2', '(1)', '1-', 'inf', 'nan', '' }) {
            try { Double.valueOf(bad); System.assert(false, bad); } catch (TypeException e) { }
        }
        Object boxed = '1,000';
        try { Double.valueOf(boxed); System.assert(false); } catch (TypeException e) { System.assertEquals('Invalid double: 1,000', e.getMessage()); }
        System.assert(Double.valueOf(' 1 ') == 1);
        System.assert(Double.valueOf('1.5d') == 1.5);
        System.assert(Double.valueOf('0x1p3') == 8);
        System.assert(Double.valueOf('.5') == 0.5);
    }

    @IsTest static void divisionByZeroFails() {
        for (String f : new List<String>{ '1 / NumberOfEmployees', '1/0', 'MOD(1,0)', '1 / NumberOfEmployees' }) {
            try { eval(f); System.assert(false, f); }
            catch (FormulaEvaluationException e) { System.assertEquals('Division by zero', e.getMessage()); }
        }
        System.assertEquals(5, eval('IF(NumberOfEmployees=0, 5, 1/NumberOfEmployees)'));
        System.assertEquals(7, eval('CASE(NumberOfEmployees, 0, 7, 1/NumberOfEmployees)'));
        System.assertEquals(3, eval('IF(AND(false, 1/0 > 0), 2, 3)'));
        System.assertEquals(null, eval('1/AnnualRevenue'));
        System.assertEquals(4, eval('8/2'));
    }

    @IsTest static void derivedFieldsRejectPut() {
        SObject o = new Opportunity();
        try { o.put('ExpectedRevenue', 5); System.assert(false); }
        catch (SObjectException e) { System.assertEquals('Field ExpectedRevenue is not editable', e.getMessage()); }
        o.put('Amount', 5);
        System.assertEquals(5, o.get('Amount'));
    }

    @IsTest static void jsonRejectsBadNumbers() {
        try { JSON.deserialize('{"AnnualRevenue":"not-a-number"}', Account.class); System.assert(false); }
        catch (JSONException e) { System.assert(e.getMessage().startsWith('Cannot deserialize instance of currency from VALUE_STRING value not-a-number')); }
        try { JSON.deserialize('[{"NumberOfEmployees":"5.5"}]', List<Account>.class); System.assert(false); }
        catch (JSONException e) { System.assert(e.getMessage().contains('instance of int')); }
        Account a = (Account) JSON.deserialize('{"AnnualRevenue":" 5","NumberOfEmployees":""}', Account.class);
        System.assertEquals(5, a.AnnualRevenue);
        System.assertEquals(0, a.NumberOfEmployees);
    }

    @IsTest static void dynamicQueriesRejectInvalidIds() {
        for (String w : new List<String>{ 'ParentId = \'null\'', 'Id != \'abc\'', 'ParentId IN (\'001000000000001\',\'x\')', 'Parent.ParentId = \'null\'' }) {
            try { Database.query('SELECT Id FROM Account WHERE ' + w); System.assert(false, w); }
            catch (QueryException e) { System.assert(e.getMessage().startsWith('invalid ID field: '), e.getMessage()); }
        }
        System.assertEquals(0, Database.query('SELECT Id FROM Account WHERE ParentId = \'\' AND Name = \'Id = x\'').size());
    }

    @IsTest static void systemObjectsAreReadOnly() {
        Schema.DescribeSObjectResult d = AsyncApexJob.SObjectType.getDescribe();
        System.assert(!d.isCreateable() && !d.isUpdateable() && !d.isDeletable());
        System.assert(Account.SObjectType.getDescribe().isCreateable());
    }
}
