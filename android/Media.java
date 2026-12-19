package org.nextdroid.setup;

import java.io.*;
import java.nio.file.*;
import java.security.MessageDigest;
import java.util.*;

public final class Media {
    public interface Source { InputStream open(String path)throws Exception; }
    public interface Encoder { void run(String[] args)throws Exception; }
    final File base,work;
    final List<String[]> sound,inputs;
    static List<String[]> rows(InputStream stream)throws IOException{
        List<String[]> list=new ArrayList<>();
        try(BufferedReader r=new BufferedReader(new InputStreamReader(stream,"UTF-8"))){
            String line;
            while((line=r.readLine())!=null)list.add(line.split("\t"));
        }
        return list;
    }
    public Media(File root,InputStream audio,InputStream media)throws IOException{
        base=new File(root,"app/Media/StreamingAssets");
        work=new File(root,".nd-media");
        sound=rows(audio); inputs=rows(media);
        if(sound.size()!=4364||inputs.size()!=17)throw new IOException("Incomplete indexes");
    }
    File track(String[] row){return new File(base,"Audio/"+row[0]);}
    File video(String[] row){return new File(base,row[0].replace(".usm",".mp4"));}
    boolean complete(File f){return f.isFile()&&f.length()>200;}
    boolean audioReady(){
        for(String[] row:sound)if(!complete(track(row)))return false;
        return true;
    }
    public boolean ready(){
        for(int i=1;i<inputs.size();i++)if(!complete(video(inputs.get(i))))return false;
        return audioReady();
    }
    void copy(Source source,String[] row,File dest)throws Exception{
        MessageDigest hash=MessageDigest.getInstance("SHA-256");
        long left=Long.parseLong(row[1]);
        byte[] buf=new byte[262144];
        try(InputStream in=source.open(row[0]);OutputStream out=new FileOutputStream(dest)){
            int n;
            while((n=in.read(buf))!=-1){
                if((left-=n)<0)throw new IOException("Unexpected size for "+row[0]);
                hash.update(buf,0,n);out.write(buf,0,n);
            }
        }
        if(left!=0||!String.format(Locale.ROOT,"%064x",new java.math.BigInteger(1,hash.digest())).equals(row[2]))
            throw new IOException("Check the PCSG00792 version for "+row[0]);
    }
    void encode(Encoder encoder,File dest,String... args)throws Exception{
        Files.createDirectories(dest.getParentFile().toPath());
        File tmp=new File(work,dest.getName());
        List<String> cmd=new ArrayList<>(Arrays.asList("-nostdin","-y","-loglevel","error"));
        Collections.addAll(cmd,args);
        cmd.add(tmp.getPath());
        try{
            encoder.run(cmd.toArray(new String[0]));
            if(!complete(tmp))throw new IOException("Empty output file");
            Files.move(tmp.toPath(),dest.toPath(),StandardCopyOption.REPLACE_EXISTING);
        }catch(Exception e){throw new IOException(dest.getName()+" · "+e.getMessage(),e);}
        finally{Files.deleteIfExists(tmp.toPath());}
    }
    static void demux(File usm,File video,File audio)throws IOException{
        try(DataInputStream in=new DataInputStream(new BufferedInputStream(new FileInputStream(usm)));
            OutputStream v=new BufferedOutputStream(new FileOutputStream(video));
            OutputStream a=new BufferedOutputStream(new FileOutputStream(audio))){
            long remaining=usm.length();
            while(remaining>=32){
                int magic=in.readInt(),size=in.readInt()-24;
                int start=Math.max(0,in.readUnsignedShort()-24),pad=in.readUnsignedShort();
                int type=in.readInt()&3;
                in.readLong();in.readLong();
                if(size<0||size>16777216||size+32>remaining)throw new IOException("Invalid USM file");
                byte[] data=new byte[size];in.readFully(data);remaining-=32+size;
                if(type!=0||size<=pad+start)continue;
                if(magic==0x40534656)v.write(data,start,size-pad-start);
                if(magic==0x40534641)a.write(data,start,size-pad-start);
            }
        }
    }
    public void convert(Source source,Encoder encoder,Installer.Progress progress)throws Exception{
        Files.createDirectories(work.toPath());
        File input=new File(work,"input"),a=new File(work,"audio.hca"),v=new File(work,"video.m2v");
        try{
            if(work.getUsableSpace()<1100000000L)throw new IOException("Free at least 1.1 GB for conversion.");
            if(!audioReady()){
                copy(source,inputs.get(0),input);
                try(RandomAccessFile f=new RandomAccessFile(input,"r")){
                    int n=0;
                    for(String[] row:sound){
                        File out=track(row);
                        if(!complete(out)){
                            f.seek(Long.parseLong(row[1]));
                            byte[] data=new byte[Integer.parseInt(row[2])];f.readFully(data);
                            Files.write(a.toPath(),data);
                            encode(encoder,out,"-f","hca","-i",a.getPath(),"-c:a","libvorbis","-q:a","3");
                        }
                        if(++n%25==0)progress.update(n*60/sound.size());
                    }
                }
            }
            for(int i=1;i<inputs.size();i++){
                String[] row=inputs.get(i);
                progress.update(60+(i-1)*40/16);
                File out=video(row);
                if(complete(out))continue;
                copy(source,row,input);demux(input,v,a);
                List<String> cmd=new ArrayList<>(Arrays.asList("-i",v.getPath()));
                if(a.length()>0)Collections.addAll(cmd,"-i",a.getPath(),"-c:a","aac","-ar","48000","-ac","2");
                Collections.addAll(cmd,"-c:v","libx264","-pix_fmt","yuv420p","-preset","ultrafast","-threads","2","-crf","20");
                encode(encoder,out,cmd.toArray(new String[0]));
            }
            if(!ready())throw new IOException("Conversion incomplete");
            progress.update(100);
        }finally{
            for(File f:new File[]{input,a,v})Files.deleteIfExists(f.toPath());
        }
    }
}
