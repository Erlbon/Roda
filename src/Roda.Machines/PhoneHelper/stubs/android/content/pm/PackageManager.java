package android.content.pm;

public abstract class PackageManager {
    public static class NameNotFoundException extends Exception { }
    public abstract android.graphics.drawable.Drawable getApplicationIcon(String packageName) throws NameNotFoundException;
}
