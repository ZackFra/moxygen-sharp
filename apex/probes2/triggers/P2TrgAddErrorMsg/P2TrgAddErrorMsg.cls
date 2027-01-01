@IsTest
private class P2TrgAddErrorMsg {
    @IsTest
    static void check() {
        try { insert new Account(Name = 'x'); Assert.fail('no throw'); }
        catch (DmlException e) {
        Assert.areEqual('nope', e.getDmlMessage(0), '\'nope\' ;; e.getDmlMessage(0)');
        Assert.areEqual(StatusCode.FIELD_CUSTOM_VALIDATION_EXCEPTION, e.getDmlType(0), 'StatusCode.FIELD_CUSTOM_VALIDATION_EXCEPTION ;; e.getDmlType(0)');
        Assert.areEqual(1, e.getNumDml(), '1 ;; e.getNumDml()');
        }
    }
}
