@IsTest
private class P2LibBlobBad {
    @IsTest
    static void check() {
        Blob b = EncodingUtil.convertFromHex('c328');
        { Boolean thrownFlag = false; try { b.toString(); } catch (StringException ex_) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected StringException: b.toString();'); }
    }
}
