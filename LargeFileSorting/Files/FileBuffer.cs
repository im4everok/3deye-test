namespace LargeFileSorting.Files;

public static class FileBuffer
{
    // .net file stream default - 4kb. Ours - 64kb. 
    // the bigger the buffer, the smaller % of overhead thats caused by OS operations
    // 100GB in 4KB - 26 mil reads, in 64kb - 1.6 mil
    // did not count this in --memory, so if we increase it, gap with calc will be bigger 
    // gap = max-files-per-merge * 1 buffer, 128 files * 64kb = 8mb. 128*1mb=128mb 
    // + output worker writers/reader

    //benchmark for 1 GB:
    // Buffer	Run 1	Run 2	Run 3	Average
    // 4 KB	    26.7 s	25.4 s	25.9 s	26.0 s
    // 64 KB	25.1 s	23.8 s	23.9 s	24.3 s
    // 1 MB	    25.2 s	24.3 s	24.1 s	24.5 s
    public const int SizeBytes = 64 * 1024;
}
