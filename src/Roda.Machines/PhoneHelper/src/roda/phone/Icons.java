// Roda addition (12 Dec 2026, Milestone A, 2742A). Licensed under the Apache License 2.0, like the rest of this tree.
//
// Roda's helper on the phone: asks Android itself for the apps' icons, so they are the ones the phone shows, drawings
// and two-layer icons included. Roda sends this file to the phone's temporary folder and starts it there through adb,
// as scrcpy does with its own part; it is not an app, nothing is installed, and it ends when the icons are sent.
//
//   CLASSPATH=/data/local/tmp/roda-phone-icons.jar app_process / roda.phone.Icons <pixels> <package>...
//
// For each package it prints one line, "RODA-ICON <package> <bytes>", then that many bytes of PNG (0 when Android has
// no icon for it), and at the end the line "RODA-DONE".
package roda.phone;

import android.content.Context;
import android.content.pm.PackageManager;
import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.graphics.drawable.Drawable;
import android.os.Looper;

import java.io.BufferedOutputStream;
import java.io.ByteArrayOutputStream;
import java.io.FileDescriptor;
import java.io.FileOutputStream;
import java.io.OutputStream;
import java.lang.reflect.Constructor;
import java.lang.reflect.Field;
import java.lang.reflect.Method;

public final class Icons {
    private Icons() {
    }

    public static void main(String[] args) {
        int status = 0;
        try {
            int pixels = Math.max(16, Math.min(512, Integer.parseInt(args[0])));
            PackageManager packages = systemContext().getPackageManager();
            OutputStream out = new BufferedOutputStream(new FileOutputStream(FileDescriptor.out), 1 << 16);
            for (int i = 1; i < args.length; i++) {
                byte[] png = icon(packages, args[i], pixels);
                out.write(("RODA-ICON " + args[i] + " " + png.length + "\n").getBytes("US-ASCII"));
                out.write(png);
                out.flush();
            }
            out.write("RODA-DONE\n".getBytes("US-ASCII"));
            out.flush();
        } catch (Throwable t) {
            System.err.println("roda-phone-icons: " + t);
            status = 1;
        }
        System.exit(status);   // Android's own threads would keep the process alive
    }

    private static byte[] icon(PackageManager packages, String name, int pixels) {
        try {
            Drawable drawable = packages.getApplicationIcon(name);
            Bitmap bitmap = Bitmap.createBitmap(pixels, pixels, Bitmap.Config.ARGB_8888);
            drawable.setBounds(0, 0, pixels, pixels);
            drawable.draw(new Canvas(bitmap));
            ByteArrayOutputStream png = new ByteArrayOutputStream();
            bitmap.compress(Bitmap.CompressFormat.PNG, 100, png);
            return png.toByteArray();
        } catch (Throwable t) {
            System.err.println("roda-phone-icons: " + name + ": " + t);
            return new byte[0];
        }
    }

    /** Android's own context, made the way a program started with app_process can: without an app around it. */
    private static Context systemContext() throws Exception {
        if (Looper.getMainLooper() == null) {
            Looper.prepareMainLooper();
        }
        Class<?> type = Class.forName("android.app.ActivityThread");
        Object thread;
        try {
            Constructor<?> make = type.getDeclaredConstructor();
            make.setAccessible(true);
            thread = make.newInstance();
            Field current = type.getDeclaredField("sCurrentActivityThread");
            current.setAccessible(true);
            current.set(null, thread);
        } catch (Throwable t) {
            thread = type.getMethod("systemMain").invoke(null);
        }
        Method method = type.getDeclaredMethod("getSystemContext");
        method.setAccessible(true);
        Context context = (Context) method.invoke(thread);
        try {
            // Android draws a two-layer icon with the resources of "the application"; there is none here, so give
            // it one that stands on the system's context
            Object application = Class.forName("android.app.Application").getDeclaredConstructor().newInstance();
            Field base = Class.forName("android.content.ContextWrapper").getDeclaredField("mBase");
            base.setAccessible(true);
            base.set(application, context);
            Field initial = type.getDeclaredField("mInitialApplication");
            initial.setAccessible(true);
            initial.set(thread, application);
        } catch (Throwable t) {
            System.err.println("roda-phone-icons: no application: " + t);
        }
        return context;
    }
}
