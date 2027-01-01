@IsTest
private class P2JsonMissing {
    @IsTest
    static void check() {
        Dto p = (Dto) JSON.deserialize('{}', Dto.class);
        Assert.isNull(p.a, 'p.a');
        Assert.isNull(p.s, 'p.s');
    }

    class Dto { Integer a; String s; }
}
