@IsTest
private class PrimitiveMathTest {
    @IsTest
    static void addsIntegers() {
        Assert.areEqual(7, PrimitiveMath.add(3, 4), '3 + 4');
    }

    @IsTest
    static void subtractsIntegers() {
        Assert.areEqual(2, PrimitiveMath.subtract(5, 3), '5 - 3');
    }

    @IsTest
    static void multipliesIntegers() {
        Assert.areEqual(12, PrimitiveMath.multiply(3, 4), '3 * 4');
    }

    @IsTest
    static void dividesIntegers() {
        Assert.areEqual(4, PrimitiveMath.divide(12, 3), '12 / 3');
    }

    @IsTest
    static void modsIntegers() {
        Assert.areEqual(1, PrimitiveMath.modulus(10, 3), '10 mod 3');
    }

    @IsTest
    static void absolutesNegatives() {
        Assert.areEqual(8, PrimitiveMath.absolute(-8), 'abs -8');
    }

    @IsTest
    static void picksLargerAndSmaller() {
        Assert.areEqual(9, PrimitiveMath.larger(4, 9), 'max');
        Assert.areEqual(4, PrimitiveMath.smaller(4, 9), 'min');
    }

    @IsTest
    static void clampsValues() {
        Assert.areEqual(1, PrimitiveMath.clamp(0, 1, 5), 'below');
        Assert.areEqual(5, PrimitiveMath.clamp(9, 1, 5), 'above');
        Assert.areEqual(3, PrimitiveMath.clamp(3, 1, 5), 'inside');
    }

    @IsTest
    static void scalesDecimals() {
        Assert.areEqual(7.5, PrimitiveMath.scale(2.5, 3), '2.5 * 3');
    }

    @IsTest
    static void comparesIntegerAndDecimal() {
        Assert.isTrue(PrimitiveMath.sameNumber(50, 50.0), '50 equals 50.0');
        Assert.areNotEqual(50, 51, 'different numbers');
    }

    @IsTest
    static void sumsLists() {
        Assert.areEqual(10, PrimitiveMath.sum(new List<Integer>{ 1, 2, 3, 4 }), 'sum');
    }

    @IsTest
    static void rejectsUnequalSums() {
        Assert.areNotEqual(0, PrimitiveMath.sum(new List<Integer>{ 2, 2 }), 'sum is not zero');
    }
}
