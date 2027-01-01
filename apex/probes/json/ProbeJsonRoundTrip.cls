@IsTest
private class ProbeJsonRoundTrip {
    @IsTest
    static void check() {
        Dto d = new Dto();
        d.name = 'x';
        d.count = 2;
        Dto back = (Dto) JSON.deserialize(JSON.serialize(d), Dto.class);
        Assert.areEqual('x', back.name, 'areEqual(\'x\', back.name)');
        Assert.areEqual(2, back.count, 'areEqual(2, back.count)');
    }

    class Dto { public String name; public Integer count; }
}
