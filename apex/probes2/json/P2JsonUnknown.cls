@IsTest
private class P2JsonUnknown {
    @IsTest
    static void check() {
        Dto p = (Dto) JSON.deserialize('{"a":1,"zzz":2}', Dto.class);
        Assert.areEqual(1, p.a, '1 ;; p.a');
    }

    class Dto { Integer a; }
}
