package org.nextdroid.setup;

import android.app.Activity;
import android.os.Bundle;
import android.content.Intent;
import android.net.Uri;
import android.database.Cursor;
import android.provider.DocumentsContract;
import android.view.*;
import android.widget.*;
import java.io.*;
import com.antonkarpenko.ffmpegkit.*;

public final class SetupActivity extends Activity {
    private TextView status;
    private ProgressBar bar;
    private Button action;
    private CheckBox highFps;

    private TextView hint;
    private Installer installer;
    private Media media;
    private volatile boolean busy;
    private int step;
    private TextView label(String s,int size,int color,LinearLayout layout){
        TextView t=new TextView(this);t.setText(s);t.setTextColor(color);
        t.setTextSize(size);t.setGravity(Gravity.CENTER);t.setPadding(8,6,8,6);
        layout.addView(t,new LinearLayout.LayoutParams(-1,-2));return t;
    }
    @Override public void onCreate(Bundle state){
        super.onCreate(state);
        ScrollView scroll=new ScrollView(this);scroll.setFillViewport(true);
        LinearLayout box=new LinearLayout(this);box.setOrientation(LinearLayout.VERTICAL);
        box.setGravity(Gravity.CENTER);box.setPadding(40,24,40,24);box.setBackgroundColor(0xff101e30);
        scroll.addView(box);setContentView(scroll);
        label("NextDroid",32,0xff65eee0,box);
        status=label("Checking files…",16,0xffeff6ff,box);
        bar=new ProgressBar(this,null,android.R.attr.progressBarStyleHorizontal);
        box.addView(bar,new LinearLayout.LayoutParams(-1,-2));
        highFps=new CheckBox(this);
        highFps.setText("Enable 60 FPS (experimental)");
        highFps.setTextColor(0xffeff6ff);
        highFps.setChecked(getSharedPreferences("video",MODE_PRIVATE).getBoolean("highFps",false));
        highFps.setVisibility(View.GONE);
        box.addView(highFps);
        action=new Button(this);action.setAllCaps(false);action.setBackgroundColor(0xff65eee0);
        action.setTextColor(0xff102030);action.setPadding(48,12,48,12);box.addView(action);
        hint=label("Files are prepared on this device. Keep the app open during conversion.",13,0xffa7becf,box);
        action.setOnClickListener(v->{
            if(step==3){play();return;}
            Intent i=new Intent(step==1?Intent.ACTION_OPEN_DOCUMENT:Intent.ACTION_OPEN_DOCUMENT_TREE);
            if(step==1)i.addCategory(Intent.CATEGORY_OPENABLE).setType("*/*");
            try{startActivityForResult(i,step);}
            catch(Exception e){status.setText("Could not open the file picker.");}
        });
        run(0,null);
    }
    private void play(){
        boolean unlocked=highFps.isChecked();
        getSharedPreferences("video",MODE_PRIVATE).edit().putBoolean("highFps",unlocked).apply();
        startActivity(new Intent().setClassName(this,"com.unity3d.player.UnityPlayerActivity")
            .putExtra("nextdroid.maxRefresh",unlocked?60:0));
        finish();
    }
    @Override protected void onActivityResult(int request,int result,Intent data){
        super.onActivityResult(request,result,data);
        if(result==RESULT_OK&&data!=null&&data.getData()!=null&&(request==1||request==2)&&!busy)
            run(request,data.getData());
    }
    @Override public void onBackPressed(){if(!busy)super.onBackPressed();}
    private InputStream open(Uri u)throws IOException{
        InputStream s=getContentResolver().openInputStream(u);
        if(s==null)throw new IOException("Could not open the file");
        return s;
    }
    private String child(Uri tree,String parent,String name)throws IOException{
        Uri children=DocumentsContract.buildChildDocumentsUriUsingTree(tree,parent);
        try(Cursor c=getContentResolver().query(children,new String[]{"document_id","_display_name"},null,null,null)){
            if(c!=null)while(c.moveToNext())if(name.equals(c.getString(1)))return c.getString(0);
        }
        throw new IOException("Missing "+name+". Select the PCSG00792 folder.");
    }
    private void run(int job,Uri uri){
        busy=true;action.setVisibility(View.GONE);bar.setVisibility(View.VISIBLE);
        bar.setIndeterminate(true);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        if(job>0)status.setText(job==1?"Checking the ZIP…":"Checking PCSG00792…");
        Installer.Progress progress=p->runOnUiThread(()->{
            bar.setIndeterminate(false);bar.setProgress(p);
            status.setText((job==1?"Installing the patch and DLC":p<60?"Converting audio":"Converting videos")+" · "+p+" %");
        });
        new Thread(()->{
            String error="";
            try{
                File root=getExternalFilesDir(null);
                if(root==null)throw new IOException("Storage is unavailable");
                installer=new Installer(root,getAssets().open("files.tsv"));
                installer.recover();
                media=new Media(root,getAssets().open("audio.tsv"),getAssets().open("media.tsv"));
                if(job==1){
                    try(InputStream zip=open(uri)){installer.install(zip,progress);}
                }else if(job==2){
                    String folder=child(uri,child(uri,DocumentsContract.getTreeDocumentId(uri),"Media"),"StreamingAssets");
                    FFmpegKitConfig.setSessionHistorySize(2);
                    media.convert(path->{
                        String id=folder;
                        for(String part:path.split("/"))id=child(uri,id,part);
                        return open(DocumentsContract.buildDocumentUriUsingTree(uri,id));
                    },args->{
                        if(!ReturnCode.isSuccess(FFmpegKit.executeWithArguments(args).getReturnCode()))
                            throw new IOException("FFmpeg failed");
                    },progress);
                }
                step=!installer.ready()?1:!media.ready()?2:3;
            }catch(Exception|LinkageError e){
                android.util.Log.e("NextDroidSetup","Import",e);
                error="Installation failed. "+e.getMessage()+"\n";
                step=job==2?2:1;
            }
            final String msg=error;
            runOnUiThread(()->{
                busy=false;
                getWindow().clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
                if(isFinishing()||isDestroyed())return;
                if(step==3){
                    highFps.setVisibility(View.VISIBLE);
                    hint.setText("Off by default (30 FPS). At 60 FPS the device may run hotter and use more power.");
                }
                bar.setVisibility(View.GONE);
                status.setText(msg+(step==1?"1 of 2 · Select Digimon World - Next Order (English Patched)[NoNpDrm].zip":
                    step==2?"2 of 2 · Select the PCSG00792 folder from your Vita3K installation to prepare audio and videos.":"Ready to play."));
                action.setText(step==1?"Choose ZIP":step==2?"Choose PCSG00792":"Play");
                action.setVisibility(View.VISIBLE);
            });
        },"NextDroidSetup").start();
    }
}
