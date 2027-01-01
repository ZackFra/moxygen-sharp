@IsTest
private class P2LibFormulaEval {
    @IsTest
    static void check() {
        FormulaEval.FormulaInstance f = Formula.builder().withType(Account.SObjectType).withReturnType(FormulaEval.FormulaReturnType.INTEGER).withFormula('NumberOfEmployees * 2').build();
        Assert.areEqual(8, Integer.valueOf(f.evaluate(new Account(NumberOfEmployees = 4))), '8 ;; Integer.valueOf(f.evaluate(new Account(NumberOfEmployees = 4)))');
    }
}
