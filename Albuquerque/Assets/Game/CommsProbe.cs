using System.Collections;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        IEnumerator CommsOnly()
        {
            var phone=walker.menu.Phone;
            var app=phone.Comms;
            var clock=walker.menu.Clock;
            var cast=GetComponent<Cast>();
            void Enter()=>phone.Navigate(0,0);
            void Down()=>phone.Navigate(0,1);
            void Right()=>phone.Navigate(1,0);

            phone.Toggle();
            yield return new WaitForSeconds(.7f);
            Enter(); Enter();
            yield return Snap("VelaContacts");
            Check(app.Screen==Mobile.View.Contacts && app.Count==8 && DisplayMatches("VelaLCD"),"Vela contacts");
            Enter(); Enter(); Enter();
            Check(app.Screen==Mobile.View.Compose && app.Count==3,"SMS choices");
            Down(); Enter();
            string sent=PhoneBook.Walter[0].Replies[1];
            Check(app.Thread.Count==1 && app.Thread[0].Sent && app.Thread[0].Text==sent,"send to Jesse");
            phone.Toggle();
            yield return new WaitForSeconds(.5f);
            cast.SwitchTo(true);
            yield return null;
            Check(app.Star && app.Book.Unread[0],"Star delivery while stowed");
            phone.Toggle();
            yield return new WaitForSeconds(.7f);
            Enter(); Enter();
            yield return Snap("StarContacts");
            Check(app.Count==7 && DisplayMatches("StarLCD"),"Star contacts");
            Down(); Enter(); Enter(); Enter();
            Check(app.Drafts[0]=="Йо, как дела?","new conversation opener");
            phone.Back(); phone.Back(); phone.Back(); phone.Back();
            Right(); Enter(); Enter();
            Check(app.Screen==Mobile.View.Thread && !app.Book.Unread[0] && app.Thread.Count==1 &&
                !app.Thread[0].Sent && app.Thread[0].Text==sent,"read shared text on Star");
            Enter(); Down(); Enter();
            yield return Snap("StarReply");
            phone.Toggle();
            yield return new WaitForSeconds(.5f);
            cast.SwitchTo(false);
            yield return null;
            Check(app.Book.Unread[0] && app.Book.Threads[0].Count==2 &&
                app.Book.Threads[0][1].Text==PhoneBook.Jesse[0].Replies[1],"reply delivered to Walter");

            // Skip the wait, keeping the same event path as normal play.
            clock.Advance(18.5-clock.ActiveSeconds);
            yield return null;
            Check(app.CanRead && app.Book.Unread[1],"scheduled SMS from Skyler");
            phone.Toggle();
            yield return new WaitForSeconds(.7f);
            Enter(); Right(); Enter(); Enter();
            Check(app.Person==1 && !app.Book.Unread[1],"newest conversation first");
            Enter(); Enter();
            clock.Advance(3.6);
            yield return null;
            Check(app.Thread.Count==3 && app.Thread[2].Text==PhoneBook.Walter[1].Answers[0],"contact reply");
            yield return Snap("VelaReply");
            phone.Toggle();
            yield return new WaitForSeconds(.5f);
            clock.Advance(60.5-clock.ActiveSeconds);
            yield return null;
            Check(app.State==Mobile.Line.Ringing && !phone.Open,"pocket call");
            yield return Shot("PocketCall");
            clock.Advance(16.1);
            yield return null;
            Check(app.State==Mobile.Line.Idle && app.Book.Missed==1,"missed call");
            phone.Toggle();
            yield return new WaitForSeconds(.7f);
            Enter(); Right(); Right(); Enter();
            Check(app.Screen==Mobile.View.Calls && app.Count==1 && app.Book.Missed==0,"call log");
            Enter();
            Check(app.State==Mobile.Line.Dialing && app.Caller==PhoneBook.Walter[1],"callback");
            clock.Advance(2.2);
            yield return null;
            Check(app.State==Mobile.Line.Talking,"outbound connection");
            phone.Back();
            Check(app.State==Mobile.Line.Idle && app.Book.Calls[0].Kind=="Исходящий","end call");
            // Start the next two calls from their normal in-game time slots.
            clock.Advance(2361.5-clock.ActiveSeconds);
            yield return null;
            Check(app.State==Mobile.Line.Ringing && app.Caller==PhoneBook.Walter[0],"night call");
            Enter();
            Check(app.State==Mobile.Line.Talking,"accepted incoming call");
            phone.Back();
            clock.Advance(7260.5-clock.ActiveSeconds);
            yield return null;
            phone.Back();
            Check(app.State==Mobile.Line.Idle && app.Book.Calls[0].Kind=="Отклонён","declined call");
            Debug.Log($"ABQ COMMS complete. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }
    }
}
