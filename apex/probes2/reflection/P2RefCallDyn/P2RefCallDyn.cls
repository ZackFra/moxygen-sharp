@IsTest
private class P2RefCallDyn {
    @IsTest
    static void check() {
        Callable c = (Callable) Type.forName('P2Thing').newInstance();
        Assert.areEqual(5, c.call('add', new Map<String, Object>{'a' => 2, 'b' => 3}), '5 ;; c.call(\'add\', new Map<String, Object>{\'a\' => 2, \'b\' => 3})');
    }
}
