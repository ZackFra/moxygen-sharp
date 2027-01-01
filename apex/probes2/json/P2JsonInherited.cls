@IsTest
private class P2JsonInherited {
    @IsTest
    static void check() {
        Kid k = (Kid) JSON.deserialize('{"a":1,"b":2}', Kid.class);
        Assert.areEqual(3, k.a + k.b, '3 ;; k.a + k.b');
    }

    virtual class Base { Integer a; }
    class Kid extends Base { Integer b; }
}
