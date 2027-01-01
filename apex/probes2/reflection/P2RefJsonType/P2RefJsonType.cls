@IsTest
private class P2RefJsonType {
    @IsTest
    static void check() {
        P2Thing t = (P2Thing) JSON.deserialize('{"v":4}', Type.forName('P2Thing'));
        Assert.areEqual(4, t.v, '4 ;; t.v');
    }
}
