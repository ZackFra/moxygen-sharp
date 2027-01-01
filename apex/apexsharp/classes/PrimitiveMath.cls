public class PrimitiveMath {
    public static Integer add(Integer left, Integer right) {
        return left + right;
    }

    public static Integer subtract(Integer left, Integer right) {
        return left - right;
    }

    public static Integer multiply(Integer left, Integer right) {
        return left * right;
    }

    public static Integer divide(Integer left, Integer right) {
        return left / right;
    }

    public static Integer modulus(Integer left, Integer right) {
        return Math.mod(left, right);
    }

    public static Integer absolute(Integer value) {
        return Math.abs(value);
    }

    public static Integer larger(Integer left, Integer right) {
        return Math.max(left, right);
    }

    public static Integer smaller(Integer left, Integer right) {
        return Math.min(left, right);
    }

    public static Integer clamp(Integer value, Integer low, Integer high) {
        if (value < low) {
            return low;
        }
        if (value > high) {
            return high;
        }
        return value;
    }

    public static Decimal scale(Decimal value, Decimal factor) {
        return value * factor;
    }

    public static Boolean sameNumber(Object left, Object right) {
        return left == right;
    }

    public static Integer sum(List<Integer> values) {
        Integer total = 0;
        for (Integer value : values) {
            total += value;
        }
        return total;
    }
}
