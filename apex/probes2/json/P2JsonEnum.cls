@IsTest
private class P2JsonEnum {
    @IsTest
    static void check() {
        Dto p = (Dto) JSON.deserialize('{"c":"GREEN"}', Dto.class);
        Assert.areEqual(C.GREEN, p.c, 'C.GREEN ;; p.c');
        Assert.areEqual('{"c":"GREEN"}', JSON.serialize(p), '\'{"c":"GREEN"}\' ;; JSON.serialize(p)');
    }

    enum C { RED, GREEN }
    class Dto { C c; }
}
