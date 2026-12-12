package cn.local.ouc.electricity504;

import android.content.Context;
import android.util.TypedValue;
import android.view.Gravity;
import android.view.View;
import android.widget.Button;
import android.widget.LinearLayout;
import android.widget.TextView;

/** Respect the system's sp font conversion, including Android 14's nonlinear scaling. */
public final class ResponsiveViews {
    private static int dp(Context c,int n){return Math.round(n*c.getResources().getDisplayMetrics().density);}

    public static void wrap(TextView text){
        text.setSingleLine(false);
        text.setHorizontallyScrolling(false);
        text.setMaxLines(Integer.MAX_VALUE);
        text.setEllipsize(null);
        text.setIncludeFontPadding(true);
    }
    public static Button button(Context c,String label){
        Button b=new Button(c);b.setText(label);b.setAllCaps(false);
        wrap(b);b.setTextSize(TypedValue.COMPLEX_UNIT_SP,16);
        b.setMinHeight(dp(c,54));b.setMinimumHeight(dp(c,54));
        b.setMinWidth(0);b.setMinimumWidth(0);
        b.setPadding(dp(c,14),dp(c,12),dp(c,14),dp(c,12));
        return b;
    }

    public static final class BoundedColumn extends LinearLayout {
        public BoundedColumn(Context c){super(c);setOrientation(VERTICAL);}
        @Override protected void onMeasure(int widthSpec,int heightSpec){
            int width=MeasureSpec.getSize(widthSpec);
            if(MeasureSpec.getMode(widthSpec)!=MeasureSpec.UNSPECIFIED)
                widthSpec=MeasureSpec.makeMeasureSpec(Math.min(width,dp(getContext(),720)),MeasureSpec.EXACTLY);
            super.onMeasure(widthSpec,heightSpec);
        }
    }

    public static final class MeterValueRow extends LinearLayout {
        private final TextView value,unit;
        private int mode=-1;
        public MeterValueRow(Context c,TextView value,TextView unit){
            super(c);this.value=value;this.unit=unit;
            wrap(value);wrap(unit);value.setTextDirection(View.TEXT_DIRECTION_LTR);
            addView(value,new LayoutParams(LayoutParams.WRAP_CONTENT,LayoutParams.WRAP_CONTENT));
            addView(unit,new LayoutParams(LayoutParams.WRAP_CONTENT,LayoutParams.WRAP_CONTENT));
        }
        @Override protected void onMeasure(int widthSpec,int heightSpec){
            int available=Math.max(0,MeasureSpec.getSize(widthSpec)-getPaddingLeft()-getPaddingRight());
            float valueWidth=value.getPaint().measureText(value.getText().toString())+value.getCompoundPaddingLeft()+value.getCompoundPaddingRight();
            float unitWidth=unit.getPaint().measureText(unit.getText().toString())+unit.getCompoundPaddingLeft()+unit.getCompoundPaddingRight();
            int wanted=MeasureSpec.getMode(widthSpec)==MeasureSpec.UNSPECIFIED||valueWidth+unitWidth+dp(getContext(),8)<=available?HORIZONTAL:VERTICAL;
            if(mode!=wanted){
                mode=wanted;setOrientation(wanted);setBaselineAligned(wanted==HORIZONTAL);setGravity(Gravity.START|Gravity.BOTTOM);
                int width=wanted==HORIZONTAL?LayoutParams.WRAP_CONTENT:LayoutParams.MATCH_PARENT;
                value.setLayoutParams(new LayoutParams(width,LayoutParams.WRAP_CONTENT));
                LayoutParams unitParams=new LayoutParams(width,LayoutParams.WRAP_CONTENT);
                if(wanted==HORIZONTAL)unitParams.leftMargin=dp(getContext(),8);else unitParams.topMargin=dp(getContext(),2);
                unit.setLayoutParams(unitParams);
            }
            super.onMeasure(widthSpec,heightSpec);
        }
    }
}
