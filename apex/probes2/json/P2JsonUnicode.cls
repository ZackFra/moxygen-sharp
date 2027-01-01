@IsTest
private class P2JsonUnicode {
    @IsTest
    static void check() {
        Assert.areEqual('é\n"', (String) JSON.deserializeUntyped('"\\u00e9\\n\\""'), '\'é\\n"\' ;; (String) JSON.deserializeUntyped(\'"\\\\u00e9\\\\n\\\\""\')');
    }
}
