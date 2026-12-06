// Pre-fight and post-fight talk for the career opponents (read by RivalTalk at runtime).
// Each line is "Speaker: text". Variables are set from code before a knot is played.
VAR rematch = false
VAR flawless = false
VAR knockout = false

=== pre_opp_01_tin_man ===
Ringside: A rookie rustbucket steps up. Nobody expects much.
{rematch: Tin Man: You again? I patched my rivets!|Tin Man: Hope your bolts are tightened!}
-> END
=== win_opp_01_tin_man ===
{knockout: Tin Man: *clank* ...my head is on backwards.|Tin Man: Fine. You win. Don't tell the others.}
-> END
=== lose_opp_01_tin_man ===
Tin Man: Beaten by a Tin Man! Go back to the garage.
-> END

=== pre_opp_02_sparky ===
Ringside: Sparky has welded his gloves shut, and it shows.
{rematch: Sparky: Round two! I recharged just for you.|Sparky: Catch a face full of static!}
-> END
=== win_opp_02_sparky ===
{flawless: Sparky: Not one hit landed... are you even plugged in?|Sparky: My fuse is blown. Good fight.}
-> END
=== lose_opp_02_sparky ===
Sparky: Bzzzt! Better luck next spark.
-> END

=== pre_opp_03_bulldozer ===
Ringside: Bulldozer, the Scrapyard Boss. Nothing has ever stood in his way.
{rematch: Bulldozer: I flattened a car since last time. You're next.|Bulldozer: Nothing survives the crusher!}
-> END
=== win_opp_03_bulldozer ===
{knockout: Bulldozer: The crusher... got crushed.|Bulldozer: You're the first one who kept moving. Respect.}
-> END
=== lose_opp_03_bulldozer ===
Bulldozer: Another one for the scrap pile.
-> END

=== pre_opp_04_neon_kid ===
Ringside: Neon Kid dashes across the ring before the bell even rings.
{rematch: Neon Kid: Told you, too fast for you!|Neon Kid: Too fast for your optics!}
-> END
=== win_opp_04_neon_kid ===
Neon Kid: Whoa. You read my moves. Nobody does that.
-> END
=== lose_opp_04_neon_kid ===
Neon Kid: Blink and you missed it!
-> END

=== pre_opp_05_ronin_x ===
Ringside: Ronin-X bows. A duelist does not waste a single move.
{rematch: Ronin-X: Your rhythm has changed. Good.|Ronin-X: Show me your rhythm.}
-> END
=== win_opp_05_ronin_x ===
Ronin-X: A clean strike. I yield, with honour.
-> END
=== lose_opp_05_ronin_x ===
Ronin-X: Too slow. Train, then return.
-> END

=== pre_opp_06_volt_king ===
Ringside: The Street Circuit crowd chants for the Volt King.
{rematch: Volt King: Last time was a warm-up. I'm at full charge now!|Volt King: Feel 10,000 volts in the ring!}
-> END
=== win_opp_06_volt_king ===
{knockout: Volt King: ...the crown is yours. The lights are out.|Volt King: The circuit is yours, champ.}
-> END
=== lose_opp_06_volt_king ===
Volt King: Long live the King!
-> END

=== pre_opp_07_anvil_9 ===
Ringside: Anvil-9 was forged, not built.
{rematch: Anvil-9: I've been hardened since our last bout.|Anvil-9: Try blocking this, lightweight!}
-> END
=== win_opp_07_anvil_9 ===
Anvil-9: Cracked... I have never been cracked.
-> END
=== lose_opp_07_anvil_9 ===
Anvil-9: Your guard is paper. Come back with steel.
-> END

=== pre_opp_08_cinder ===
Ringside: Steam hisses from Cinder's pipes. The foundry crowd roars.
{rematch: Cinder: I'm running hotter this time!|Cinder: The foundry is heating up!}
-> END
=== win_opp_08_cinder ===
Cinder: I'm cooling down... you won fair and square.
-> END
=== lose_opp_08_cinder ===
Cinder: Too hot to handle, huh?
-> END

=== pre_opp_09_magma_lord ===
Ringside: The Magma Lord, boss of the Foundry. The floor glows beneath him.
{rematch: Magma Lord: You survived once. That will not happen again.|Magma Lord: Melt in the furnace!}
-> END
=== win_opp_09_magma_lord ===
{knockout: Magma Lord: The furnace goes cold.|Magma Lord: You stood in my fire and did not melt.}
-> END
=== lose_opp_09_magma_lord ===
Magma Lord: Ashes. Nothing but ashes.
-> END

=== pre_opp_10_phantom_0 ===
Ringside: Phantom Zero fades in and out of the spotlights.
{rematch: Phantom Zero: You found me once. Can you do it twice?|Phantom Zero: Every opening is mine.}
-> END
=== win_opp_10_phantom_0 ===
Phantom Zero: You hit what couldn't be hit... impossible.
-> END
=== lose_opp_10_phantom_0 ===
Phantom Zero: You never saw me coming.
-> END

=== pre_opp_11_aegis_prime ===
Ringside: Aegis Prime, grand semifinalist. His defence has never been broken.
{rematch: Aegis Prime: I studied your every move.|Aegis Prime: Only perfection reaches the belt.}
-> END
=== win_opp_11_aegis_prime ===
Aegis Prime: Imperfect, and yet victorious. The belt awaits you.
-> END
=== lose_opp_11_aegis_prime ===
Aegis Prime: Perfection was never in doubt.
-> END

=== pre_opp_12_omega_apex ===
Ringside: Ladies and gentlemen... the undefeated world champion, OMEGA APEX!
{rematch: Omega Apex: The belt does not change hands. Not today.|Omega Apex: Step into history, if you can stand!}
-> END
=== win_opp_12_omega_apex ===
{flawless: Omega Apex: Flawless. History has a new champion.|Omega Apex: ...You are the champion now.}
-> END
=== lose_opp_12_omega_apex ===
Omega Apex: History remembers only the winners.
-> END
