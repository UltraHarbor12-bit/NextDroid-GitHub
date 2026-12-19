package org.nextdroid.setup;
import java.io.*;
import java.util.*;
import org.nextdroid.setup.Media;
public class MediaTest {
 public static void main(String[] args)throws Exception{
   File root=new File(args.length>2?"test-videos":"test-media");root.mkdirs();
   Media m=new Media(root,new FileInputStream(args[0]+"/audio.tsv"),new FileInputStream(args[0]+"/media.tsv"));
   if(args.length>2)m.sound.clear();
   m.convert(path->new FileInputStream(new File(args[1],path)),cmd->{
     List<String> c=new ArrayList<>();c.add("ffmpeg");Collections.addAll(c,cmd);
     if(new ProcessBuilder(c).inheritIO().start().waitFor()!=0)throw new IOException("FFmpeg");
   },System.out::println);
   if(!m.ready())throw new AssertionError();
 }
}
