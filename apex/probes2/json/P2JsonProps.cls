@IsTest
private class P2JsonProps {
    @IsTest
    static void check() {
        Dto p = (Dto) JSON.deserialize('{"a":5}', Dto.class);
        Assert.areEqual(5, p.a, '5 ;; p.a');
        Assert.areEqual('{"a":5}', JSON.serialize(p), '\'{"a":5}\' ;; JSON.serialize(p)');
    }

    class Dto { public Integer a { get; set; } }
}
