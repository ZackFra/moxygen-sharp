@IsTest
private class P2LibBlobBad {
    @IsTest
    static void check() {
        Blob b = EncodingUtil.convertFromHex('c328');
        { Boolean thrown_ = false; try { b.toString(); } catch (StringException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected StringException: b.toString();'); }
    }
}
