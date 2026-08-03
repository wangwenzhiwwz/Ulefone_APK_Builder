package com.ulefone.retailshowcase;

import android.app.Activity;
import android.os.Bundle;
import android.view.View;
import android.view.WindowManager;
import android.widget.ImageView;

public final class MainActivity extends Activity {
    private static final int FLAGS = View.SYSTEM_UI_FLAG_FULLSCREEN | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION
            | View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN
            | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_LAYOUT_STABLE;
    @Override public void onCreate(Bundle state) {
        super.onCreate(state);
        __KEEP_AWAKE__
        ImageView image = new ImageView(this);
        image.setBackgroundColor((int)__BACKGROUND_COLOR__);
        image.setScaleType(ImageView.ScaleType.__SCALE_TYPE__);
        image.setImageResource(R.drawable.showcase);
        image.setSystemUiVisibility(__IMMERSIVE_FLAGS__);
        setContentView(image);
    }
    @Override public void onWindowFocusChanged(boolean focused) {
        super.onWindowFocusChanged(focused);
        if (focused) getWindow().getDecorView().setSystemUiVisibility(__IMMERSIVE_FLAGS__);
    }
}
