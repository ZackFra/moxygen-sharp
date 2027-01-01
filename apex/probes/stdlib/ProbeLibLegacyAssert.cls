@IsTest
private class ProbeLibLegacyAssert {
    @IsTest
    static void check() {
        System.assert(true);
        System.assertEquals(1, 1);
        System.assertNotEquals(1, 2);
    }
}
