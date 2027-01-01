@IsTest
private class P2LibBlobBad {
    @IsTest
    static void check() {
        Blob b = EncodingUtil.convertFromHex('c328');
        { Boolean thrownFlag = false; try { b.toString(); } catch (StringException caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected StringException: b.toString();'); }
    }
}
